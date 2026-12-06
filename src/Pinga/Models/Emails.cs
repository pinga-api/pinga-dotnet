namespace Pinga;

/// <summary>Corpo de <c>POST /v1/emails</c>: por template (<c>Template</c> + <c>Variables</c>) ou HTML direto (<c>Html</c>/<c>Text</c> + <c>Subject</c>).</summary>
public sealed class SendEmailRequest
{
    public TemplateRef? Template { get; set; }
    public EmailAddress? Recipient { get; set; }
    public IDictionary<string, object?>? Variables { get; set; }
    public string? Subject { get; set; }
    public MailAddress? From { get; set; }
    public MailAddress? To { get; set; }
    public string? Html { get; set; }
    public string? Text { get; set; }
    public IDictionary<string, string>? Headers { get; set; }
    /// <summary>Ex.: <c>transactional</c>.</summary>
    public string? Category { get; set; }
}

/// <summary>Referência a um template por <c>Id</c> ou <c>Slug</c>.</summary>
public sealed class TemplateRef
{
    public TemplateRef() { }
    public static TemplateRef BySlug(string slug) => new() { Slug = slug };
    public static TemplateRef ById(string id) => new() { Id = id };
    public string? Id { get; set; }
    public string? Slug { get; set; }
}

public sealed class SendEmailResponse : PingaObject
{
    public string DeliveryId { get; init; } = "";
    public string Status { get; init; } = "";
    public string? BlockedReason { get; init; }
}

/// <summary>Opções de <c>Emails.SendAsync</c>.</summary>
public sealed class SendEmailOptions : RequestOptions
{
    /// <summary>Envio de teste: renderiza o rascunho do template em vez da versão publicada.</summary>
    public bool? Test { get; set; }
}
