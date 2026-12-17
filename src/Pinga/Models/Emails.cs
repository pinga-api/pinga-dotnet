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

/// <summary>Corpo de <c>POST /v1/emails/validate</c>.</summary>
internal sealed class ValidateEmailRequest
{
    public string Email { get; set; } = "";
}

/// <summary>Resultado de <c>Emails.ValidateAsync</c>.</summary>
public sealed class EmailValidation : PingaObject
{
    /// <summary>O endereço avaliado.</summary>
    public string Email { get; init; } = "";

    /// <summary>
    /// <c>deliverable</c>, <c>undeliverable</c> ou <c>unknown</c> (constantes em <see cref="EmailValidationResult"/>).
    /// É string, não enum: um valor novo da API chega aqui sem quebrar a desserialização.
    /// </summary>
    public string Result { get; init; } = "";

    /// <summary>
    /// Por que o endereço foi recusado: <c>invalid_syntax</c>, <c>likely_typo</c> ou <c>undeliverable_domain</c>
    /// (constantes em <see cref="EmailValidationReason"/>). <c>null</c> quando não há motivo.
    /// </summary>
    public string? Reason { get; init; }

    /// <summary>Endereço provável quando parece erro de digitação (ex.: <c>ana@gmail.com</c> para <c>ana@gmial.com</c>).</summary>
    public string? Suggestion { get; init; }
}

/// <summary>Valores conhecidos de <see cref="EmailValidation.Result"/>.</summary>
public static class EmailValidationResult
{
    public const string Deliverable = "deliverable";
    public const string Undeliverable = "undeliverable";
    public const string Unknown = "unknown";
}

/// <summary>Valores conhecidos de <see cref="EmailValidation.Reason"/>.</summary>
public static class EmailValidationReason
{
    public const string InvalidSyntax = "invalid_syntax";
    public const string LikelyTypo = "likely_typo";
    public const string UndeliverableDomain = "undeliverable_domain";
}
