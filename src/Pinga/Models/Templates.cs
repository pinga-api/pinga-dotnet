using System.Text.Json;

namespace Pinga;

/// <summary>Declaração de uma variável do template.</summary>
public sealed class TemplateVariable : PingaObject
{
    public string Name { get; set; } = "";
    /// <summary>Ex.: <c>string</c>, <c>number</c>, <c>boolean</c>, <c>list</c>.</summary>
    public string Type { get; set; } = "string";
    public bool Required { get; set; }
    public string? UiSubtype { get; set; }
    public JsonElement? Example { get; set; }
    public JsonElement? ItemSchema { get; set; }
    public string? Fallback { get; set; }
}

public sealed class CreateTemplateRequest
{
    public string Slug { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string? FromAddress { get; set; }
    public string? Subject { get; set; }
    /// <summary>Corpo em MJML/HTML com variáveis <c>{{ nome }}</c>.</summary>
    public string? Body { get; set; }
    public string? TextBody { get; set; }
    public JsonElement? Document { get; set; }
    public IList<TemplateVariable>? Variables { get; set; }
}

public sealed class UpdateTemplateRequest
{
    public string? Name { get; set; }
    public string? Description { get; set; }
    public string? FromAddress { get; set; }
    public string? Subject { get; set; }
    public string? Body { get; set; }
    public string? TextBody { get; set; }
    public JsonElement? Document { get; set; }
    public IList<TemplateVariable>? Variables { get; set; }
    public bool? SetActive { get; set; }
    /// <summary>Controle de concorrência otimista: falha se o template mudou desde então.</summary>
    public DateTimeOffset? ExpectedUpdatedAt { get; set; }
}

public sealed class TemplateVersion : PingaObject
{
    public string Id { get; init; } = "";
    public int? Version { get; init; }
    public string Status { get; init; } = "";
    public string Kind { get; init; } = "";
    public string Subject { get; init; } = "";
    public string? Preheader { get; init; }
    public string Body { get; init; } = "";
    public string HtmlBody { get; init; } = "";
    public string? TextBody { get; init; }
    public JsonElement? Document { get; init; }
    public IReadOnlyList<TemplateVariable> Variables { get; init; } = [];
    public bool IsActive { get; init; }
    public string? ChangeSummary { get; init; }
    public DateTimeOffset? PublishedAt { get; init; }
    public int? RestoredFromVersion { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}

public sealed class Template : PingaObject
{
    public string Id { get; init; } = "";
    public string Slug { get; init; } = "";
    public string Name { get; init; } = "";
    public string? Description { get; init; }
    public string? FromAddress { get; init; }
    public string Kind { get; init; } = "";
    public string? Channel { get; init; }
    public DateTimeOffset? ArchivedAt { get; init; }
    public TemplateVersion? ActiveVersion { get; init; }
    public bool HasDraft { get; init; }
    public TemplateVersion? Draft { get; init; }
    public IReadOnlyList<TemplateVersion>? Versions { get; init; }
    public JsonElement? Warnings { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }
}

public sealed class TemplateListItem : PingaObject
{
    public string Id { get; init; } = "";
    public string Slug { get; init; } = "";
    public string Name { get; init; } = "";
    public string? Description { get; init; }
    public string? FromAddress { get; init; }
    public int? ActiveVersionNumber { get; init; }
    public bool HasDraft { get; init; }
    public string? Channel { get; init; }
    public DateTimeOffset? ArchivedAt { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }
}

public sealed class ListTemplatesParams : ListParams
{
    public string? Search { get; set; }
    public bool? IsActive { get; set; }
    public bool? Archived { get; set; }
    public bool? IncludeArchived { get; set; }
}

public sealed class GetTemplateParams
{
    /// <summary>Versão publicada a devolver. Padrão: a ativa.</summary>
    public int? Version { get; set; }
    public bool? IncludeVersions { get; set; }
}

public sealed class ListTemplateVersionsParams : ListParams { }

public sealed class DeleteTemplateRequest
{
    public string? Reason { get; set; }
}

public sealed class PublishTemplateRequest
{
    public string? ChangeSummary { get; set; }
    public IList<TemplateVariable>? Variables { get; set; }
}

public sealed class ArchiveTemplateRequest
{
    public string? Reason { get; set; }
}

public sealed class DeletionPreflightBlocker : PingaObject
{
    public string Type { get; init; } = "";
    public JsonElement? Items { get; init; }
    public DateTimeOffset? LastDeliveryAt { get; init; }
    [System.Text.Json.Serialization.JsonPropertyName("count_24h")]
    public int? Count24h { get; init; }
    public DateTimeOffset? ArchivedAt { get; init; }
    public string? Message { get; init; }
}

public sealed class TemplateDeletionPreflight : PingaObject
{
    public IReadOnlyList<DeletionPreflightBlocker> Blockers { get; init; } = [];
    public bool CanDelete { get; init; }
    public bool CanDeleteWithForce { get; init; }
}

public sealed class PreviewTemplateRequest
{
    public IDictionary<string, object?>? Variables { get; set; }
}

public sealed class PreviewTemplateResponse : PingaObject
{
    public string Subject { get; init; } = "";
    public string Html { get; init; } = "";
    public string? Text { get; init; }
    public int? Version { get; init; }
}

public sealed class DiffTemplateVersionParams
{
    /// <summary>Versão contra a qual comparar. Padrão: a anterior.</summary>
    public int? Against { get; set; }
}

/// <summary>Diferença entre duas versões. <see cref="Changes"/> segue o formato do contrato.</summary>
public sealed class DiffTemplateVersionResponse : PingaObject
{
    public int FromVersion { get; init; }
    public int ToVersion { get; init; }
    public DateTimeOffset? FromPublishedAt { get; init; }
    public DateTimeOffset? ToPublishedAt { get; init; }
    public JsonElement Changes { get; init; }
}

public sealed class RestoreTemplateVersionRequest
{
    public string? ChangeSummary { get; set; }
}

public sealed class RestoreWarning : PingaObject
{
    public string Code { get; init; } = "";
    public string Message { get; init; } = "";
    public JsonElement? Details { get; init; }
}

public sealed class RestoreTemplateVersionResponse : PingaObject
{
    public TemplateVersion Version { get; init; } = new();
    public int RestoredFromVersion { get; init; }
    public IReadOnlyList<RestoreWarning> Warnings { get; init; } = [];
}

public sealed class ExportTemplateParams
{
    /// <summary>Formato do export (<c>as</c>).</summary>
    public string? As { get; set; }
}

/// <summary>Envelope de export de template. É o mesmo formato que <c>Templates.ImportAsync</c> aceita de volta.</summary>
public sealed class TemplateExport : PingaObject
{
    public string Version { get; set; } = "";
    public DateTimeOffset? ExportedAt { get; set; }
    public JsonElement? Source { get; set; }
    public JsonElement? Template { get; set; }
    public JsonElement? VersionData { get; set; }
}

public sealed class ImportTemplateResponse : PingaObject
{
    public Template Template { get; init; } = new();
    public IReadOnlyList<string> Warnings { get; init; } = [];
}

/// <summary>Opções de <c>Templates.DeleteAsync</c>.</summary>
public sealed class DeleteTemplateOptions : RequestOptions
{
    /// <summary>Apaga mesmo sem arquivar antes. Não dispensa os demais bloqueios (ver <c>DeletionPreflightAsync</c>).</summary>
    public bool? Force { get; set; }
}

/// <summary>Opções de <c>Templates.PreviewAsync</c>.</summary>
public sealed class PreviewTemplateOptions : RequestOptions
{
    /// <summary>Versão publicada a renderizar. Padrão: a ativa.</summary>
    public int? Version { get; set; }
    /// <summary>Renderiza o rascunho em vez de uma versão publicada.</summary>
    public bool? UseDraft { get; set; }
}

/// <summary>Opções de <c>Templates.ImportAsync</c>.</summary>
public sealed class ImportTemplateOptions : RequestOptions
{
    /// <summary>Importa sob outro slug.</summary>
    public string? Slug { get; set; }
    /// <summary>Importa sob outro nome.</summary>
    public string? Name { get; set; }
}
