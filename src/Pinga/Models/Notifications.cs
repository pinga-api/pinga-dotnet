namespace Pinga;

public sealed class NotificationChannel
{
    public string Channel { get; set; } = "email";
    public string TemplateId { get; set; } = "";
    public string? WhatsappPhoneNumberId { get; set; }
    public string? WhatsappTemplatePublicationId { get; set; }
}

public sealed class CreateNotificationTypeRequest
{
    public string Slug { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public bool? IsActive { get; set; }
    public IList<NotificationChannel>? Channels { get; set; }
    public string? NotificationCategoryId { get; set; }
}

public sealed class UpdateNotificationTypeRequest
{
    public string? Name { get; set; }
    public string? Description { get; set; }
    public bool? IsActive { get; set; }
    public string? NotificationCategoryId { get; set; }
    public IList<NotificationChannel>? Channels { get; set; }
}

public sealed class NotificationChannelInfo : PingaObject
{
    public string Channel { get; init; } = "";
    public string TemplateId { get; init; } = "";
    public string? WhatsappPhoneNumberId { get; init; }
    public string? WhatsappTemplatePublicationId { get; init; }
}

/// <summary>Tipo de notificação: um evento do seu produto ligado a um template.</summary>
public sealed class NotificationType : PingaObject
{
    public string Id { get; init; } = "";
    public string Slug { get; init; } = "";
    public string Name { get; init; } = "";
    public string? Description { get; init; }
    public bool IsActive { get; init; }
    public string? NotificationCategoryId { get; init; }
    public IReadOnlyList<NotificationChannelInfo> Channels { get; init; } = [];
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }
}

public sealed class TriggerRecipient
{
    public string? Email { get; set; }
    public string? Name { get; set; }
    public string? Phone { get; set; }
}

public sealed class TriggerNotificationRequest
{
    public TriggerRecipient Recipient { get; set; } = new();
    public IDictionary<string, object?>? Variables { get; set; }
    public IDictionary<string, string>? Metadata { get; set; }
}

public sealed class TriggerDeliveryResult : PingaObject
{
    public string Channel { get; init; } = "";
    public string? DeliveryId { get; init; }
    public string Status { get; init; } = "";
    public string? Reason { get; init; }
}

public sealed class TriggerNotificationResponse : PingaObject
{
    public string TriggerId { get; init; } = "";
    public IReadOnlyList<TriggerDeliveryResult> Deliveries { get; init; } = [];
}

public sealed class ListNotificationTypesParams : ListParams { }
