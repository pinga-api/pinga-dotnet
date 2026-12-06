// Smoke de integração: o SDK de verdade contra uma API de verdade.
//
// Parametrizado por base URL. Sem PINGA_SMOKE_BASE_URL, a suíte é pulada.
//
// Contra a stack de E2E local do monorepo (`e2e/`, API em http://localhost:8080):
//
//   PINGA_SMOKE_BASE_URL=http://localhost:8080 PINGA_SMOKE_PROVISION=1 dotnet test tests/Pinga.SmokeTests
//
// `PINGA_SMOKE_PROVISION=1` cria um tenant isolado pela fixture `/internal/test/organizations`, que só
// existe na stack de E2E — e o smoke recusa provisionar fora de loopback. Contra qualquer outro
// ambiente, passe a chave e o remetente:
//
//   PINGA_SMOKE_BASE_URL=... PINGA_API_KEY=pg_test_... PINGA_SMOKE_FROM=no-reply@seu-dominio \
//   PINGA_SMOKE_TO=sink@seu-dominio dotnet test tests/Pinga.SmokeTests
//
// O smoke manda emails de verdade (um envio, um reenvio idempotente e um disparo de tipo de
// notificação). Fora da stack local, use um destinatário que você controla.
using System.Net.Http.Json;
using System.Text.Json;

namespace Pinga.SmokeTests;

/// <summary>Fact que só roda com PINGA_SMOKE_BASE_URL definido.</summary>
public sealed class SmokeFactAttribute : FactAttribute
{
    public SmokeFactAttribute()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("PINGA_SMOKE_BASE_URL")))
        {
            Skip = "Defina PINGA_SMOKE_BASE_URL para rodar o smoke.";
        }
    }
}

/// <summary>Tenant, cliente e um template publicado, compartilhados pelos testes.</summary>
public sealed class SmokeFixture : IAsyncLifetime
{
    public string RunId { get; } = $"{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds():x}{Random.Shared.Next(0x1000, 0xffff):x}";
    public string BaseUrl { get; } = (Environment.GetEnvironmentVariable("PINGA_SMOKE_BASE_URL") ?? "").TrimEnd('/');
    public PingaClient Pinga { get; private set; } = null!;
    public string From { get; private set; } = "";
    public string To { get; private set; } = "";
    public string TemplateSlug => $"sdk_smoke_{RunId}";
    public string TemplateId { get; private set; } = "";

    public async Task InitializeAsync()
    {
        if (BaseUrl.Length == 0) return;
        string apiKey;
        if (Environment.GetEnvironmentVariable("PINGA_SMOKE_PROVISION") == "1")
        {
            (apiKey, From) = await ProvisionAsync();
            To = $"sdk-smoke-{RunId}@example.com";
        }
        else
        {
            apiKey = Environment.GetEnvironmentVariable("PINGA_API_KEY") ?? "";
            From = Environment.GetEnvironmentVariable("PINGA_SMOKE_FROM") ?? "";
            To = Environment.GetEnvironmentVariable("PINGA_SMOKE_TO") ?? "";
            if (apiKey.Length == 0 || From.Length == 0 || To.Length == 0)
            {
                throw new InvalidOperationException("Sem PINGA_SMOKE_PROVISION=1, defina PINGA_API_KEY, PINGA_SMOKE_FROM e PINGA_SMOKE_TO.");
            }
        }
        Pinga = new PingaClient(new PingaOptions { ApiKey = apiKey, BaseUrl = BaseUrl });

        var created = await Pinga.Templates.CreateAsync(new CreateTemplateRequest
        {
            Slug = TemplateSlug,
            Name = $"SDK smoke {RunId}",
            FromAddress = From,
            Subject = "Oi {{ nome }}",
            Body = "<p>Oi {{ nome }}, este é o smoke do SDK .NET.</p>",
        });
        TemplateId = created.Id;
    }

    private async Task<(string ApiKey, string From)> ProvisionAsync()
    {
        var host = new Uri(BaseUrl).Host;
        if (host is not ("localhost" or "127.0.0.1" or "::1" or "[::1]"))
        {
            throw new InvalidOperationException($"PINGA_SMOKE_PROVISION só roda contra loopback, não contra {host}");
        }
        using var http = new HttpClient();
        using var response = await http.PostAsJsonAsync($"{BaseUrl}/internal/test/organizations",
            new { name = $"SDK smoke {RunId}", slug = $"sdk-smoke-{RunId}", plan = "growth" });
        if ((int)response.StatusCode != 201) throw new InvalidOperationException($"Provisionamento falhou: {(int)response.StatusCode}");
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return (
            body.RootElement.GetProperty("api_key").GetProperty("plaintext").GetString()!,
            body.RootElement.GetProperty("org").GetProperty("default_sender_email").GetString()!);
    }

    public Task DisposeAsync() => Task.CompletedTask;
}

public sealed class SmokeTests(SmokeFixture f) : IClassFixture<SmokeFixture>
{
    private static async Task<T> WaitForAsync<T>(string label, Func<Task<T>> read, Func<T, bool> done)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(30);
        for (;;)
        {
            var value = await read();
            if (done(value)) return value;
            if (DateTimeOffset.UtcNow > deadline) throw new TimeoutException($"Tempo esgotado esperando {label}");
            await Task.Delay(500);
        }
    }

    [SmokeFact]
    public async Task Atualiza_publica_e_pagina_versoes()
    {
        var pinga = f.Pinga;
        var slug = $"sdk_smoke_v_{f.RunId}";
        var created = await pinga.Templates.CreateAsync(new CreateTemplateRequest
        {
            Slug = slug, Name = $"SDK smoke versões {f.RunId}", FromAddress = f.From, Subject = "Oi {{ nome }}", Body = "<p>Oi {{ nome }}</p>",
        });
        await pinga.Templates.UpdateAsync(created.Id, new UpdateTemplateRequest { Subject = "Olá {{ nome }}" });
        var published = await pinga.Templates.PublishAsync(created.Id, new PublishTemplateRequest { ChangeSummary = "smoke" });
        Assert.Equal(created.Id, published.Id);

        var bySlug = await pinga.Templates.GetBySlugAsync(slug);
        Assert.Equal(created.Id, bySlug.Id);

        var versions = new List<int>();
        await foreach (var version in pinga.Templates.ListVersions(created.Id, new ListTemplateVersionsParams { Limit = 1 }))
        {
            if (version.Version is { } n) versions.Add(n);
        }
        versions.Sort();
        Assert.Equal([1, 2], versions);
    }

    [SmokeFact]
    public async Task Envia_reaproveita_a_chave_e_acompanha_a_entrega()
    {
        var pinga = f.Pinga;
        var request = new SendEmailRequest
        {
            Template = TemplateRef.BySlug(f.TemplateSlug),
            Recipient = new EmailAddress(f.To, "Smoke"),
            Variables = new Dictionary<string, object?> { ["nome"] = "Smoke" },
            Category = "transactional",
        };
        var key = $"sdk-dotnet-smoke-{f.RunId}";
        var first = await pinga.Emails.SendAsync(request, new SendEmailOptions { IdempotencyKey = key });
        var replay = await pinga.Emails.SendAsync(request, new SendEmailOptions { IdempotencyKey = key });
        Assert.Equal(first.DeliveryId, replay.DeliveryId);

        var delivery = await WaitForAsync("a entrega sair da fila", () => pinga.Deliveries.GetAsync(first.DeliveryId), d => d.Status != "queued");
        Assert.Contains(delivery.Status, new[] { "sent", "delivered" });

        var page = await pinga.Deliveries.List(new ListDeliveriesParams { RecipientEmail = f.To, Limit = 10 }).GetPageAsync();
        Assert.Contains(first.DeliveryId, page.Data.Select(d => d.Id));
    }

    [SmokeFact]
    public async Task Dispara_um_tipo_de_notificacao()
    {
        var pinga = f.Pinga;
        var typeSlug = $"sdk-dotnet-smoke-{f.RunId}";
        await pinga.Notifications.CreateAsync(new CreateNotificationTypeRequest
        {
            Slug = typeSlug,
            Name = "SDK smoke .NET",
            IsActive = true,
            Channels = [new NotificationChannel { Channel = "email", TemplateId = f.TemplateId }],
        });
        var triggered = await pinga.Notifications.TriggerAsync(typeSlug, new TriggerNotificationRequest
        {
            Recipient = new TriggerRecipient { Email = f.To },
            Variables = new Dictionary<string, object?> { ["nome"] = "Smoke" },
        });
        Assert.False(string.IsNullOrEmpty(triggered.TriggerId));

        var listed = new List<string>();
        await foreach (var type in pinga.Notifications.List()) listed.Add(type.Slug);
        Assert.Contains(typeSlug, listed);
    }

    [SmokeFact]
    public async Task Gerencia_supressoes()
    {
        var email = $"suprimido-{f.RunId}@example.com";
        await f.Pinga.Suppressions.CreateAsync(new CreateSuppressionRequest { Email = email, Reason = "manual" });
        var page = await f.Pinga.Suppressions.List(new ListSuppressionsParams { Search = email }).GetPageAsync();
        Assert.Contains(email, page.Data.Select(s => s.Email));
        await f.Pinga.Suppressions.DeleteAsync(email);
    }

    [SmokeFact]
    public async Task Gerencia_webhooks()
    {
        var created = await f.Pinga.Webhooks.CreateAsync(new CreateWebhookRequest { Url = $"https://example.com/sdk-smoke/{f.RunId}", Events = ["email.delivered"] });
        Assert.StartsWith("whsec_", created.Secret);
        var fetched = await f.Pinga.Webhooks.GetAsync(created.Webhook.Id);
        Assert.Equal(created.Webhook.Id, fetched.Webhook.Id);
        await f.Pinga.Webhooks.DeleteAsync(created.Webhook.Id);
    }

    [SmokeFact]
    public async Task Devolve_problem_details_como_PingaException()
    {
        var error = await Assert.ThrowsAsync<PingaException>(() => f.Pinga.Templates.GetAsync("00000000-0000-7000-8000-000000000000"));
        Assert.Equal(404, error.Status);
        Assert.StartsWith("https://pinga.api.br/errors/", error.Type);
        Assert.False(string.IsNullOrEmpty(error.TraceId));
    }

    [SmokeFact]
    public async Task Recusa_chave_invalida_com_401()
    {
        const string invalid = "pg_test_invalidinvalidinvalidinvalid00";
        var anonymous = new PingaClient(new PingaOptions { ApiKey = invalid, BaseUrl = f.BaseUrl });
        var error = await Assert.ThrowsAsync<PingaException>(() => anonymous.Deliveries.List().GetPageAsync());
        Assert.Equal(401, error.Status);
        Assert.DoesNotContain(invalid, error.ToString());
    }
}
