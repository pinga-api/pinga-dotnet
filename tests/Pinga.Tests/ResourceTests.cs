using System.Net;

namespace Pinga.Tests;

/// <summary>Cada método público chama a operação certa: método HTTP, path e Idempotency-Key.</summary>
public class ResourceTests
{
    private const string Page = """{"data":[],"has_more":false}""";

    public static TheoryData<string, string, string, bool> Calls() => new()
    {
        { "Emails.SendAsync", "POST", "/v1/emails", true },
        { "Emails.ValidateAsync", "POST", "/v1/emails/validate", false },
        { "Notifications.CreateAsync", "POST", "/v1/notifications", true },
        { "Notifications.List", "GET", "/v1/notifications", false },
        { "Notifications.GetAsync", "GET", "/v1/notifications/slug1", false },
        { "Notifications.UpdateAsync", "PUT", "/v1/notifications/slug1", true },
        { "Notifications.DeleteAsync", "DELETE", "/v1/notifications/slug1", false },
        { "Notifications.TriggerAsync", "POST", "/v1/notifications/slug1/trigger", true },
        { "Templates.CreateAsync", "POST", "/v1/templates", true },
        { "Templates.List", "GET", "/v1/templates", false },
        { "Templates.GetAsync", "GET", "/v1/templates/t1", false },
        { "Templates.GetBySlugAsync", "GET", "/v1/templates/by-slug/slug1", false },
        { "Templates.UpdateAsync", "PUT", "/v1/templates/t1", true },
        { "Templates.DeleteAsync", "DELETE", "/v1/templates/t1", false },
        { "Templates.DeletionPreflightAsync", "GET", "/v1/templates/t1/deletion-preflight", false },
        { "Templates.ListVersions", "GET", "/v1/templates/t1/versions", false },
        { "Templates.PublishAsync", "POST", "/v1/templates/t1/publish", true },
        { "Templates.DiscardDraftAsync", "DELETE", "/v1/templates/t1/draft", false },
        { "Templates.ArchiveAsync", "POST", "/v1/templates/t1/archive", false },
        { "Templates.UnarchiveAsync", "POST", "/v1/templates/t1/unarchive", false },
        { "Templates.PreviewAsync", "POST", "/v1/templates/t1/preview", false },
        { "Templates.DiffVersionAsync", "GET", "/v1/templates/t1/versions/2/diff", false },
        { "Templates.RestoreVersionAsync", "POST", "/v1/templates/t1/versions/2/restore", true },
        { "Templates.ExportAsync", "GET", "/v1/templates/t1/export", false },
        { "Templates.ExportVersionAsync", "GET", "/v1/templates/t1/versions/2/export", false },
        { "Templates.ImportAsync", "POST", "/v1/templates/import", true },
        { "Deliveries.List", "GET", "/v1/deliveries", false },
        { "Deliveries.GetAsync", "GET", "/v1/deliveries/d1", false },
        { "Deliveries.ResendAsync", "POST", "/v1/deliveries/d1/resend", true },
        { "Deliveries.ListWebhookAttempts", "GET", "/v1/deliveries/d1/webhook-attempts", false },
        { "Webhooks.CreateAsync", "POST", "/v1/webhooks", false },
        { "Webhooks.List", "GET", "/v1/webhooks", false },
        { "Webhooks.GetAsync", "GET", "/v1/webhooks/w1", false },
        { "Webhooks.UpdateAsync", "PUT", "/v1/webhooks/w1", false },
        { "Webhooks.DeleteAsync", "DELETE", "/v1/webhooks/w1", false },
        { "Webhooks.RotateSecretAsync", "POST", "/v1/webhooks/w1/rotate-secret", false },
        { "Webhooks.TestAsync", "POST", "/v1/webhooks/w1/test", false },
        { "Webhooks.ListAttempts", "GET", "/v1/webhooks/w1/attempts", false },
        { "Webhooks.ReactivateAsync", "POST", "/v1/webhooks/w1/reactivate", false },
        { "Webhooks.ReplayFailedAsync", "POST", "/v1/webhooks/w1/replay-failed", false },
        { "Suppressions.CreateAsync", "POST", "/v1/suppressions", false },
        { "Suppressions.List", "GET", "/v1/suppressions", false },
        { "Suppressions.DeleteAsync", "DELETE", "/v1/suppressions/a%40b.c", false },
    };

    private static Task Invoke(PingaClient p, string name) => name switch
    {
        "Emails.SendAsync" => p.Emails.SendAsync(new SendEmailRequest()),
        "Emails.ValidateAsync" => p.Emails.ValidateAsync("ana@exemplo.com.br"),
        "Notifications.CreateAsync" => p.Notifications.CreateAsync(new CreateNotificationTypeRequest()),
        "Notifications.List" => p.Notifications.List().GetPageAsync(),
        "Notifications.GetAsync" => p.Notifications.GetAsync("slug1"),
        "Notifications.UpdateAsync" => p.Notifications.UpdateAsync("slug1", new UpdateNotificationTypeRequest()),
        "Notifications.DeleteAsync" => p.Notifications.DeleteAsync("slug1"),
        "Notifications.TriggerAsync" => p.Notifications.TriggerAsync("slug1", new TriggerNotificationRequest()),
        "Templates.CreateAsync" => p.Templates.CreateAsync(new CreateTemplateRequest()),
        "Templates.List" => p.Templates.List().GetPageAsync(),
        "Templates.GetAsync" => p.Templates.GetAsync("t1"),
        "Templates.GetBySlugAsync" => p.Templates.GetBySlugAsync("slug1"),
        "Templates.UpdateAsync" => p.Templates.UpdateAsync("t1", new UpdateTemplateRequest()),
        "Templates.DeleteAsync" => p.Templates.DeleteAsync("t1"),
        "Templates.DeletionPreflightAsync" => p.Templates.DeletionPreflightAsync("t1"),
        "Templates.ListVersions" => p.Templates.ListVersions("t1").GetPageAsync(),
        "Templates.PublishAsync" => p.Templates.PublishAsync("t1"),
        "Templates.DiscardDraftAsync" => p.Templates.DiscardDraftAsync("t1"),
        "Templates.ArchiveAsync" => p.Templates.ArchiveAsync("t1"),
        "Templates.UnarchiveAsync" => p.Templates.UnarchiveAsync("t1"),
        "Templates.PreviewAsync" => p.Templates.PreviewAsync("t1"),
        "Templates.DiffVersionAsync" => p.Templates.DiffVersionAsync("t1", 2),
        "Templates.RestoreVersionAsync" => p.Templates.RestoreVersionAsync("t1", 2),
        "Templates.ExportAsync" => p.Templates.ExportAsync("t1"),
        "Templates.ExportVersionAsync" => p.Templates.ExportVersionAsync("t1", 2),
        "Templates.ImportAsync" => p.Templates.ImportAsync(new TemplateExport()),
        "Deliveries.List" => p.Deliveries.List().GetPageAsync(),
        "Deliveries.GetAsync" => p.Deliveries.GetAsync("d1"),
        "Deliveries.ResendAsync" => p.Deliveries.ResendAsync("d1"),
        "Deliveries.ListWebhookAttempts" => p.Deliveries.ListWebhookAttempts("d1").GetPageAsync(),
        "Webhooks.CreateAsync" => p.Webhooks.CreateAsync(new CreateWebhookRequest()),
        "Webhooks.List" => p.Webhooks.List().GetPageAsync(),
        "Webhooks.GetAsync" => p.Webhooks.GetAsync("w1"),
        "Webhooks.UpdateAsync" => p.Webhooks.UpdateAsync("w1", new UpdateWebhookRequest()),
        "Webhooks.DeleteAsync" => p.Webhooks.DeleteAsync("w1"),
        "Webhooks.RotateSecretAsync" => p.Webhooks.RotateSecretAsync("w1"),
        "Webhooks.TestAsync" => p.Webhooks.TestAsync("w1"),
        "Webhooks.ListAttempts" => p.Webhooks.ListAttempts("w1").GetPageAsync(),
        "Webhooks.ReactivateAsync" => p.Webhooks.ReactivateAsync("w1"),
        "Webhooks.ReplayFailedAsync" => p.Webhooks.ReplayFailedAsync("w1"),
        "Suppressions.CreateAsync" => p.Suppressions.CreateAsync(new CreateSuppressionRequest()),
        "Suppressions.List" => p.Suppressions.List().GetPageAsync(),
        "Suppressions.DeleteAsync" => p.Suppressions.DeleteAsync("a@b.c"),
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, null),
    };

    [Theory]
    [MemberData(nameof(Calls))]
    public async Task Chama_a_operacao_do_contrato(string call, string method, string path, bool idempotent)
    {
        var (pinga, handler, _) = TestClient.Create();
        handler.Enqueue(HttpStatusCode.OK, call.EndsWith(".List") || call.EndsWith("Attempts") || call.EndsWith("ListVersions") ? Page : "{}");

        await Invoke(pinga, call);

        var request = Assert.Single(handler.Requests);
        Assert.Equal(method, request.Method.Method);
        Assert.Equal(path, request.Uri.AbsolutePath);
        Assert.Equal(idempotent, request.Header("Idempotency-Key") is not null);
    }

    [Fact]
    public void A_tabela_cobre_as_43_operacoes() => Assert.Equal(Operations.All.Count, Calls().Count);

    [Fact]
    public async Task Opcoes_que_viram_query()
    {
        var (pinga, handler, _) = TestClient.Create();
        handler.Enqueue(HttpStatusCode.NoContent).EnqueueJson("{}").EnqueueJson("{}");
        await pinga.Templates.DeleteAsync("t1", new DeleteTemplateRequest { Reason = "x" }, new DeleteTemplateOptions { Force = true });
        await pinga.Templates.PreviewAsync("t1", null, new PreviewTemplateOptions { Version = 3, UseDraft = false });
        await pinga.Templates.ImportAsync(new TemplateExport(), new ImportTemplateOptions { Slug = "novo" });
        Assert.Equal("?force=true", handler.Requests[0].Uri.Query);
        Assert.Equal("""{"reason":"x"}""", handler.Requests[0].Body);
        Assert.Equal("?version=3&use_draft=false", handler.Requests[1].Uri.Query);
        Assert.Equal("?slug=novo", handler.Requests[2].Uri.Query);
    }
}
