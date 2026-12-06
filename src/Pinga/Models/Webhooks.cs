namespace Pinga;

public sealed class CreateWebhookRequest
{
    public string Url { get; set; } = "";
    /// <summary>Ex.: <c>email.delivered</c>, <c>email.bounced</c>.</summary>
    public IList<string> Events { get; set; } = [];
    public string? Description { get; set; }
}

public sealed class UpdateWebhookRequest
{
    public string? Url { get; set; }
    public IList<string>? Events { get; set; }
    public bool? IsActive { get; set; }
    public string? Description { get; set; }
}

public sealed class Webhook : PingaObject
{
    public string Id { get; init; } = "";
    public string Url { get; init; } = "";
    public IReadOnlyList<string> Events { get; init; } = [];
    public string Status { get; init; } = "";
    /// <summary>Início do segredo, para reconhecer qual está em uso. O segredo inteiro só vem na criação e na rotação.</summary>
    public string SecretPrefix { get; init; } = "";
    public int ConsecutiveFailures { get; init; }
    public DateTimeOffset? LastSuccessAt { get; init; }
    public DateTimeOffset? LastFailureAt { get; init; }
    public DateTimeOffset? AutoDisabledAt { get; init; }
    public string? AutoDisabledReason { get; init; }
    public string? Description { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }
}

/// <summary>Resposta da criação e da rotação: o <see cref="Secret"/> vem em texto puro só aqui. Guarde-o.</summary>
public sealed class WebhookWithSecret : PingaObject
{
    public Webhook Webhook { get; init; } = new();
    public string Secret { get; init; } = "";

    /// <summary>Não mostra o segredo.</summary>
    public override string ToString() => $"WebhookWithSecret {{ Webhook = {Webhook.Id}, Secret = *** }}";
}

public sealed class WebhookAttempt : PingaObject
{
    public string Id { get; init; } = "";
    public string CustomerWebhookId { get; init; } = "";
    public string? EventId { get; init; }
    public string EventType { get; init; } = "";
    public int AttemptNumber { get; init; }
    public int? StatusCode { get; init; }
    public string? ResponseBody { get; init; }
    public IReadOnlyDictionary<string, string> ResponseHeaders { get; init; } = new Dictionary<string, string>();
    public int LatencyMs { get; init; }
    public string? Error { get; init; }
    public bool Succeeded { get; init; }
    public DateTimeOffset AttemptedAt { get; init; }
}

public sealed class WebhookDetail : PingaObject
{
    public Webhook Webhook { get; init; } = new();
    public IReadOnlyList<WebhookAttempt> RecentAttempts { get; init; } = [];
}

public sealed class TestWebhookResponse : PingaObject
{
    public string Message { get; init; } = "";
}

public sealed class ListWebhooksParams : ListParams
{
    public string? Status { get; set; }
}

public sealed class ListWebhookAttemptsParams : ListParams
{
    public string? EventId { get; set; }
    public string? Status { get; set; }
}

public sealed class ReplayFailedWebhookAttemptsParams
{
    public DateTimeOffset? Since { get; set; }
    public DateTimeOffset? Until { get; set; }
    public int? Max { get; set; }
}

public sealed class ReplayFailedWebhookAttemptsResponse : PingaObject
{
    public int Replayed { get; init; }
    public int Limit { get; init; }
}
