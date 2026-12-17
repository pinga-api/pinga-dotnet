using System.Net;
using System.Text.Json;

namespace Pinga.Tests;

public class CoreTests
{
    private const string Accepted = """{"delivery_id":"d1","status":"queued"}""";

    private static SendEmailRequest Email() => new()
    {
        Template = TemplateRef.BySlug("boas_vindas"),
        Recipient = new EmailAddress("ana@exemplo.com.br", "Ana"),
        Variables = new Dictionary<string, object?> { ["nome"] = "Ana" },
        Category = "transactional",
    };

    [Fact]
    public async Task Manda_bearer_user_agent_e_json_em_snake_case()
    {
        var (pinga, handler, _) = TestClient.Create();
        handler.Enqueue(HttpStatusCode.Accepted, Accepted);

        var result = await pinga.Emails.SendAsync(Email());

        Assert.Equal("d1", result.DeliveryId);
        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("https://api.test/v1/emails", request.Uri.ToString());
        Assert.Equal($"Bearer {TestClient.ApiKey}", request.Header("Authorization"));
        Assert.StartsWith($"pinga-dotnet/{PingaClient.Version}", request.Header("User-Agent"));
        using var body = JsonDocument.Parse(request.Body!);
        Assert.Equal("boas_vindas", body.RootElement.GetProperty("template").GetProperty("slug").GetString());
        Assert.Equal("ana@exemplo.com.br", body.RootElement.GetProperty("recipient").GetProperty("email").GetString());
        Assert.False(body.RootElement.TryGetProperty("html", out _)); // nulo não vai para o wire
        Assert.False(body.RootElement.TryGetProperty("Template", out _));
    }

    [Fact]
    public async Task Le_a_chave_de_PINGA_API_KEY()
    {
        var previous = Environment.GetEnvironmentVariable("PINGA_API_KEY");
        try
        {
            Environment.SetEnvironmentVariable("PINGA_API_KEY", null);
            var error = Assert.Throws<InvalidOperationException>(() => new PingaClient(new HttpClient(), new PingaOptions()));
            Assert.Contains("PINGA_API_KEY", error.Message);

            Environment.SetEnvironmentVariable("PINGA_API_KEY", "pg_test_doambiente");
            var handler = new FakeHandler().Enqueue(HttpStatusCode.NoContent);
            var pinga = new PingaClient(new HttpClient(handler), new PingaOptions { BaseUrl = "https://api.test/" });
            await pinga.Suppressions.DeleteAsync("a@b.c");
            Assert.Equal("Bearer pg_test_doambiente", handler.Requests[0].Header("Authorization"));
            Assert.Equal("https://api.test/v1/suppressions/a%40b.c", handler.Requests[0].Uri.AbsoluteUri);
        }
        finally
        {
            Environment.SetEnvironmentVariable("PINGA_API_KEY", previous);
        }
    }

    [Fact]
    public async Task Gera_chave_de_idempotencia_e_reusa_em_todas_as_retentativas()
    {
        var (pinga, handler, delays) = TestClient.Create();
        handler.Enqueue(HttpStatusCode.ServiceUnavailable, "{}")
            .EnqueueThrow(new HttpRequestException("conexão recusada"))
            .Enqueue(HttpStatusCode.Accepted, Accepted);

        await pinga.Emails.SendAsync(Email());

        Assert.Equal(3, handler.Requests.Count);
        var keys = handler.Requests.Select(r => r.Header("Idempotency-Key")).Distinct().ToList();
        var key = Assert.Single(keys);
        Assert.True(Guid.TryParse(key, out _));
        Assert.Equal(2, delays.Count);
    }

    [Fact]
    public async Task Cada_chamada_logica_ganha_uma_chave_nova()
    {
        var (pinga, handler, _) = TestClient.Create();
        handler.Enqueue(HttpStatusCode.Accepted, Accepted).Enqueue(HttpStatusCode.Accepted, Accepted);
        await pinga.Emails.SendAsync(Email());
        await pinga.Emails.SendAsync(Email());
        Assert.NotEqual(handler.Requests[0].Header("Idempotency-Key"), handler.Requests[1].Header("Idempotency-Key"));
    }

    [Fact]
    public async Task Usa_a_chave_do_chamador()
    {
        var (pinga, handler, _) = TestClient.Create();
        handler.Enqueue(HttpStatusCode.Accepted, Accepted);
        await pinga.Emails.SendAsync(Email(), new SendEmailOptions { IdempotencyKey = "pedido-123-recibo", Test = true });
        Assert.Equal("pedido-123-recibo", handler.Requests[0].Header("Idempotency-Key"));
        Assert.Equal("?test=true", handler.Requests[0].Uri.Query);
    }

    [Fact]
    public async Task Recusa_chave_em_operacao_que_nao_aceita()
    {
        var (pinga, handler, _) = TestClient.Create();
        await Assert.ThrowsAsync<ArgumentException>(() =>
            pinga.Suppressions.CreateAsync(new CreateSuppressionRequest { Email = "a@b.c" }, new RequestOptions { IdempotencyKey = "x" }));
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Escrita_sem_idempotencia_nao_manda_chave_e_nao_retenta()
    {
        var (pinga, handler, _) = TestClient.Create();
        handler.Enqueue(HttpStatusCode.InternalServerError, """{"type":"https://pinga.api.br/errors/internal","title":"Erro"}""");
        var error = await Assert.ThrowsAsync<PingaException>(() => pinga.Webhooks.CreateAsync(new CreateWebhookRequest { Url = "https://x", Events = ["email.delivered"] }));
        Assert.Equal(500, error.Status);
        var request = Assert.Single(handler.Requests);
        Assert.Null(request.Header("Idempotency-Key"));
    }

    [Fact]
    public async Task Retenta_429_respeitando_Retry_After()
    {
        var (pinga, handler, delays) = TestClient.Create();
        handler.Enqueue(HttpStatusCode.TooManyRequests, "{}", r => r.Headers.TryAddWithoutValidation("Retry-After", "3"))
            .EnqueueJson("""{"data":[],"has_more":false}""");
        await pinga.Deliveries.List().GetPageAsync();
        Assert.Equal([TimeSpan.FromSeconds(3)], delays);
    }

    [Fact]
    public async Task Retry_After_alem_do_limite_sobe_o_erro()
    {
        var (pinga, handler, delays) = TestClient.Create();
        handler.Enqueue(HttpStatusCode.TooManyRequests, """{"type":"https://pinga.api.br/errors/rate-limited"}""", r => r.Headers.TryAddWithoutValidation("Retry-After", "3600"));
        var error = await Assert.ThrowsAsync<PingaException>(() => pinga.Deliveries.GetAsync("d1"));
        Assert.Equal(429, error.Status);
        Assert.Empty(delays);
    }

    [Fact]
    public async Task Retenta_5xx_com_backoff_ate_o_limite()
    {
        var (pinga, handler, delays) = TestClient.Create(o => o.MaxRetries = 3);
        for (var i = 0; i < 4; i++) handler.Enqueue(HttpStatusCode.BadGateway, "");
        var error = await Assert.ThrowsAsync<PingaException>(() => pinga.Templates.GetAsync("t1"));
        Assert.Equal(502, error.Status);
        Assert.Equal(4, handler.Requests.Count);
        Assert.Equal(3, delays.Count);
        // Exponencial com jitter: metade fixa do teto.
        Assert.InRange(delays[0].TotalMilliseconds, 250, 500);
        Assert.InRange(delays[1].TotalMilliseconds, 500, 1000);
        Assert.InRange(delays[2].TotalMilliseconds, 1000, 2000);
    }

    [Fact]
    public async Task Max_retries_por_chamada()
    {
        var (pinga, handler, _) = TestClient.Create();
        handler.Enqueue(HttpStatusCode.ServiceUnavailable, "");
        await Assert.ThrowsAsync<PingaException>(() => pinga.Templates.GetAsync("t1", options: new RequestOptions { MaxRetries = 0 }));
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task Retenta_409_de_idempotencia_em_andamento()
    {
        var (pinga, handler, _) = TestClient.Create();
        handler.Enqueue(HttpStatusCode.Conflict, """{"type":"https://pinga.api.br/errors/idempotency-in-progress"}""")
            .Enqueue(HttpStatusCode.Accepted, Accepted);
        await pinga.Emails.SendAsync(Email());
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task Nao_retenta_4xx()
    {
        var (pinga, handler, _) = TestClient.Create();
        handler.Enqueue(HttpStatusCode.Conflict, """{"type":"https://pinga.api.br/errors/idempotency-key-reused"}""");
        await Assert.ThrowsAsync<PingaException>(() => pinga.Emails.SendAsync(Email()));
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task Problem_details_vira_PingaException_sem_vazar_a_chave()
    {
        var (pinga, handler, _) = TestClient.Create();
        handler.Enqueue((HttpStatusCode)422, """
            {"type":"https://pinga.api.br/errors/validation","title":"Requisição inválida","status":422,
             "detail":"Campos inválidos","instance":"/v1/emails","trace_id":"abc123","error":"template_variables_missing",
             "errors":{"recipient.email":["obrigatório"]},
             "variable_errors":[{"name":"nome","code":"missing"}],"campo_novo":1}
            """);

        var error = await Assert.ThrowsAsync<PingaException>(() => pinga.Emails.SendAsync(Email()));

        Assert.Equal(422, error.Status);
        Assert.Equal("https://pinga.api.br/errors/validation", error.Type);
        Assert.Equal("Requisição inválida", error.Title);
        Assert.Equal("Campos inválidos", error.Detail);
        Assert.Equal("/v1/emails", error.Instance);
        Assert.Equal("abc123", error.TraceId);
        Assert.Equal("template_variables_missing", error.Code);
        Assert.Equal("obrigatório", error.Errors!.Value.GetProperty("recipient.email")[0].GetString());
        Assert.Equal("nome", Assert.Single(error.VariableErrors!).GetProperty("name").GetString());
        Assert.Equal("422 Requisição inválida: Campos inválidos", error.Message);
        Assert.DoesNotContain(TestClient.ApiKey, error.ToString());
    }

    [Fact]
    public async Task Erro_sem_json_usa_about_blank()
    {
        var (pinga, handler, _) = TestClient.Create();
        handler.Enqueue(HttpStatusCode.NotFound, "<html>nope</html>");
        var error = await Assert.ThrowsAsync<PingaException>(() => pinga.Webhooks.DeleteAsync("w1"));
        Assert.Equal("about:blank", error.Type);
        Assert.Equal("<html>nope</html>", error.Detail);
    }

    [Fact]
    public async Task Resposta_2xx_sem_json_e_invalid_response()
    {
        var (pinga, handler, _) = TestClient.Create();
        handler.Enqueue(HttpStatusCode.OK, "isto não é json");
        var error = await Assert.ThrowsAsync<PingaException>(() => pinga.Deliveries.GetAsync("d1"));
        Assert.Equal(SdkErrorType.InvalidResponse, error.Type);
    }

    [Fact]
    public async Task Falha_de_rede_esgotada_e_connection_error_sem_a_chave()
    {
        var (pinga, handler, _) = TestClient.Create(o => o.MaxRetries = 1);
        handler.EnqueueThrow(new HttpRequestException("dns")).EnqueueThrow(new HttpRequestException("dns"));
        var error = await Assert.ThrowsAsync<PingaException>(() => pinga.Deliveries.GetAsync("d1"));
        Assert.Equal(0, error.Status);
        Assert.Equal(SdkErrorType.Connection, error.Type);
        Assert.DoesNotContain(TestClient.ApiKey, error.ToString());
    }

    [Fact]
    public async Task Timeout_por_tentativa()
    {
        var (pinga, handler, _) = TestClient.Create(o => { o.Timeout = TimeSpan.FromMilliseconds(50); o.MaxRetries = 0; });
        handler.Enqueue(async (_, ct) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(10), ct);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        var error = await Assert.ThrowsAsync<PingaException>(() => pinga.Deliveries.GetAsync("d1"));
        Assert.Equal(SdkErrorType.Timeout, error.Type);
    }

    [Fact]
    public async Task Cancelamento_do_chamador_lanca_OperationCanceledException_e_nao_retenta()
    {
        var (pinga, handler, _) = TestClient.Create();
        using var cts = new CancellationTokenSource();
        handler.Enqueue(async (_, ct) =>
        {
            cts.Cancel();
            await Task.Delay(TimeSpan.FromSeconds(10), ct);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pinga.Deliveries.GetAsync("d1", cancellationToken: cts.Token));
        Assert.Equal(cts.Token, error.CancellationToken);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task Token_ja_cancelado_lanca_OperationCanceledException_sem_requisicao()
    {
        var (pinga, handler, _) = TestClient.Create();
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pinga.Deliveries.GetAsync("d1", cancellationToken: cts.Token));
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Cancelamento_durante_a_espera_do_retry_lanca_OperationCanceledException()
    {
        var (pinga, handler, _) = TestClient.Create();
        using var cts = new CancellationTokenSource();
        handler.Enqueue((_, _) =>
        {
            cts.Cancel();
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pinga.Deliveries.GetAsync("d1", cancellationToken: cts.Token));
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task Campo_desconhecido_na_resposta_e_ignorado()
    {
        var (pinga, handler, _) = TestClient.Create();
        handler.EnqueueJson("""{"id":"s1","email":"a@b.c","reason":"manual","source":"api","created_at":"2026-12-05T10:00:00Z","novo":{"x":1},"consecutive_failures":"3"}""");
        handler.EnqueueJson("""{"id":"w1","url":"https://x","events":[],"status":"active","secret_prefix":"whsec_ab","consecutive_failures":"3","created_at":"2026-12-05T10:00:00Z","updated_at":"2026-12-05T10:00:00Z"}""");
        var suppression = await pinga.Suppressions.CreateAsync(new CreateSuppressionRequest { Email = "a@b.c" });
        Assert.Equal("a@b.c", suppression.Email);
        Assert.True(suppression.AdditionalProperties!.ContainsKey("novo"));
        var webhook = await pinga.Webhooks.ReactivateAsync("w1");
        Assert.Equal(3, webhook.ConsecutiveFailures); // inteiro serializado como string no contrato
    }

    [Fact]
    public async Task Query_em_snake_case_omite_nulos_e_serializa_datas()
    {
        var (pinga, handler, _) = TestClient.Create();
        handler.EnqueueJson("""{"data":[],"has_more":false}""");
        await pinga.Deliveries.List(new ListDeliveriesParams
        {
            Status = "bounced",
            RecipientEmail = "a+b@c.d",
            CreatedAfter = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero),
            Limit = 50,
        }).GetPageAsync();
        Assert.Equal("?status=bounced&recipient_email=a%2Bb%40c.d&created_after=2026-12-01T00%3A00%3A00%2B00%3A00&limit=50", handler.Requests[0].Uri.Query);
    }

    [Fact]
    public async Task Headers_padrao_e_por_chamada_nao_sobrescrevem_a_autorizacao()
    {
        var (pinga, handler, _) = TestClient.Create(o => o.DefaultHeaders["X-Tenant"] = "a");
        handler.EnqueueJson("""{"id":"d1"}""");
        await pinga.Deliveries.GetAsync("d1", new RequestOptions { Headers = new Dictionary<string, string> { ["X-Extra"] = "b", ["Authorization"] = "Bearer outra" } });
        var request = handler.Requests[0];
        Assert.Equal("a", request.Header("X-Tenant"));
        Assert.Equal("b", request.Header("X-Extra"));
        Assert.Equal($"Bearer {TestClient.ApiKey}", request.Header("Authorization"));
    }

    [Fact]
    public void Opcoes_e_cliente_nao_mostram_a_chave()
    {
        var options = new PingaOptions { ApiKey = TestClient.ApiKey };
        Assert.DoesNotContain(TestClient.ApiKey, options.ToString());
        Assert.DoesNotContain(TestClient.ApiKey, new PingaClient(new HttpClient(), options).ToString());
    }

    [Fact]
    public async Task Parametro_de_path_ausente()
    {
        var (pinga, _, _) = TestClient.Create();
        await Assert.ThrowsAsync<ArgumentException>(() => pinga.Deliveries.GetAsync(""));
    }

    [Fact]
    public void Retry_After_em_data_http()
    {
        var now = new DateTimeOffset(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);
        var header = new System.Net.Http.Headers.RetryConditionHeaderValue(now.AddSeconds(7));
        Assert.Equal(TimeSpan.FromSeconds(7), HttpCore.ParseRetryAfter(header, now));
        Assert.Equal(TimeSpan.Zero, HttpCore.ParseRetryAfter(new(now.AddSeconds(-5)), now));
        Assert.Null(HttpCore.ParseRetryAfter(null, now));
    }
}
