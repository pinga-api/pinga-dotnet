namespace Pinga;

public sealed class DeliveryTemplate : PingaObject
{
    public string Id { get; init; } = "";
    public string Slug { get; init; } = "";
    public int? Version { get; init; }
}

public sealed class DeliveryNotificationType : PingaObject
{
    public string Slug { get; init; } = "";
    public string? TriggerId { get; init; }
}

public sealed class DeliveryListItem : PingaObject
{
    public string Id { get; init; } = "";
    public string Mode { get; init; } = "";
    public string DeliveryMode { get; init; } = "";
    /// <summary>Ex.: <c>queued</c>, <c>sent</c>, <c>delivered</c>, <c>bounced</c>. Trate valor desconhecido com tolerância.</summary>
    public string Status { get; init; } = "";
    public EmailAddress Recipient { get; init; } = new();
    public DeliveryTemplate? Template { get; init; }
    public DeliveryNotificationType? NotificationType { get; init; }
    public string Subject { get; init; } = "";
    public string? Channel { get; init; }
    public string? Provider { get; init; }
    public string? Sender { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? SentAt { get; init; }
    public DateTimeOffset? DeliveredAt { get; init; }
    public DateTimeOffset? BouncedAt { get; init; }
    public DateTimeOffset? OpenedAt { get; init; }
    public DateTimeOffset? ClickedAt { get; init; }
}

public sealed class DeliveryEvent : PingaObject
{
    public string Type { get; init; } = "";
    public DateTimeOffset OccurredAt { get; init; }
    public IReadOnlyDictionary<string, string> Payload { get; init; } = new Dictionary<string, string>();
    public string? Channel { get; init; }
    public string? Provider { get; init; }
}

public sealed class Delivery : PingaObject
{
    public string Id { get; init; } = "";
    public string Mode { get; init; } = "";
    public string DeliveryMode { get; init; } = "";
    public string Status { get; init; } = "";
    public EmailAddress Recipient { get; init; } = new();
    public DeliveryTemplate? Template { get; init; }
    public DeliveryNotificationType? NotificationType { get; init; }
    public MailAddress From { get; init; } = new();
    public string Subject { get; init; } = "";
    public string RenderedHtml { get; init; } = "";
    public string? RenderedText { get; init; }
    public IReadOnlyDictionary<string, string> Metadata { get; init; } = new Dictionary<string, string>();
    public IReadOnlyDictionary<string, System.Text.Json.JsonElement>? Variables { get; init; }
    public IReadOnlyList<DeliveryEvent> Events { get; init; } = [];
    public string? ResendOfDeliveryId { get; init; }
    public IReadOnlyList<string> Resends { get; init; } = [];
    public string? Channel { get; init; }
    public string? Provider { get; init; }
    public string? Sender { get; init; }
    public string? FailureReason { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? StartedAt { get; init; }
    public DateTimeOffset? SentAt { get; init; }
    public DateTimeOffset? DeliveredAt { get; init; }
    public DateTimeOffset? BouncedAt { get; init; }
    public DateTimeOffset? OpenedAt { get; init; }
    public DateTimeOffset? ClickedAt { get; init; }
    public DateTimeOffset? FailedAt { get; init; }
}

public sealed class ListDeliveriesParams : ListParams
{
    public string? Status { get; set; }
    public string? Mode { get; set; }
    public string? Channel { get; set; }
    public string? TemplateId { get; set; }
    public string? NotificationTypeSlug { get; set; }
    public string? RecipientEmail { get; set; }
    public string? RecipientEmailContains { get; set; }
    /// <summary>Busca livre (<c>q</c>).</summary>
    public string? Q { get; set; }
    public DateTimeOffset? CreatedAfter { get; set; }
    public DateTimeOffset? CreatedBefore { get; set; }
}

public sealed class ResendDeliveryRequest
{
    /// <summary>Reenvia para outro destinatário.</summary>
    public EmailAddress? OverrideRecipient { get; set; }
    public string? Reason { get; set; }
}

public sealed class ResendDeliveryResponse : PingaObject
{
    public string DeliveryId { get; init; } = "";
    public string OriginalDeliveryId { get; init; } = "";
    public string Status { get; init; } = "";
    public string? BlockedReason { get; init; }
}

public sealed class ListDeliveryWebhookAttemptsParams : ListParams
{
    public string? EventId { get; set; }
    public string? EventType { get; set; }
    /// <summary>Ex.: <c>succeeded</c>, <c>failed</c>.</summary>
    public string? Status { get; set; }
}
