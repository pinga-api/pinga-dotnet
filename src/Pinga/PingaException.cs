using System.Net.Http.Headers;
using System.Text.Json;

namespace Pinga;

/// <summary>
/// <c>Type</c> dos erros que nascem no próprio SDK, sem resposta HTTP (<c>Status</c> é <c>0</c>). Os erros que a
/// API devolve trazem o <c>type</c> do Problem Details, uma URI como <c>https://pinga.api.br/errors/validation</c>.
/// </summary>
public static class SdkErrorType
{
    /// <summary>Falha de rede: DNS, conexão recusada, TLS.</summary>
    public const string Connection = "connection_error";
    /// <summary>A tentativa passou do timeout.</summary>
    public const string Timeout = "timeout";
    /// <summary>
    /// Não é mais emitido desde a 0.3.0: cancelar o <see cref="CancellationToken"/> da chamada
    /// lança <see cref="OperationCanceledException"/>, como no resto do .NET. A constante fica
    /// para não quebrar quem a referencia.
    /// </summary>
    public const string Aborted = "aborted";
    /// <summary>Resposta 2xx com corpo que não é JSON válido.</summary>
    public const string InvalidResponse = "invalid_response";
}

/// <summary>
/// Erro de toda chamada do SDK. Para lógica de programa, use <see cref="Type"/>: é a URI estável do Problem
/// Details (RFC 9457) e não muda entre versões. <see cref="Title"/> e <see cref="Detail"/> são texto para humanos.
/// </summary>
public sealed class PingaException : Exception
{
    /// <summary>Status HTTP. <c>0</c> quando o erro nasceu no SDK, sem resposta (ver <see cref="SdkErrorType"/>).</summary>
    public int Status { get; }
    /// <summary>URI estável do tipo do erro, ou um valor de <see cref="SdkErrorType"/>.</summary>
    public string Type { get; }
    public string? Title { get; }
    public string? Detail { get; }
    public string? Instance { get; }
    /// <summary>Identificador do trace da requisição. Mande junto ao pedir suporte.</summary>
    public string? TraceId { get; }
    /// <summary>Código legível por máquina presente em alguns erros (<c>error</c>), ex.: <c>template_variables_missing</c>.</summary>
    public string? Code { get; }
    /// <summary>
    /// <c>errors</c> do Problem Details. Na validação (422) é um objeto campo → mensagens; na renderização de
    /// template, uma lista com etapa, linha e coluna.
    /// </summary>
    public JsonElement? Errors { get; }
    /// <summary>Variáveis de template ausentes ou inválidas no envio.</summary>
    public IReadOnlyList<JsonElement>? VariableErrors { get; }
    /// <summary>Headers da resposta, quando houver.</summary>
    public HttpResponseHeaders? Headers { get; }
    /// <summary>Corpo bruto da resposta (até 500 caracteres quando não é JSON).</summary>
    public string? Body { get; }

    public PingaException(
        int status,
        string type,
        string? title = null,
        string? detail = null,
        string? instance = null,
        string? traceId = null,
        string? code = null,
        JsonElement? errors = null,
        IReadOnlyList<JsonElement>? variableErrors = null,
        HttpResponseHeaders? headers = null,
        string? body = null,
        Exception? innerException = null)
        : base(BuildMessage(status, type, title, detail), innerException)
    {
        Status = status;
        Type = type;
        Title = title;
        Detail = detail;
        Instance = instance;
        TraceId = traceId;
        Code = code;
        Errors = errors;
        VariableErrors = variableErrors;
        Headers = headers;
        Body = body;
    }

    internal static PingaException FromResponse(HttpResponseMessage response, string bodyText)
    {
        JsonElement? problem = null;
        if (!string.IsNullOrEmpty(bodyText))
        {
            try
            {
                using var doc = JsonDocument.Parse(bodyText);
                if (doc.RootElement.ValueKind == JsonValueKind.Object) problem = doc.RootElement.Clone();
            }
            catch (JsonException)
            {
            }
        }

        string? Str(string name) =>
            problem is { } p && p.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String && v.GetString() is { Length: > 0 } s ? s : null;

        JsonElement? errors = problem is { } pe && pe.TryGetProperty("errors", out var e) && e.ValueKind is not JsonValueKind.Null ? e : null;
        IReadOnlyList<JsonElement>? variableErrors =
            problem is { } pv && pv.TryGetProperty("variable_errors", out var ve) && ve.ValueKind == JsonValueKind.Array ? ve.EnumerateArray().ToList() : null;

        return new PingaException(
            status: (int)response.StatusCode,
            type: Str("type") ?? "about:blank",
            title: Str("title") ?? (string.IsNullOrEmpty(response.ReasonPhrase) ? null : response.ReasonPhrase),
            detail: Str("detail") ?? (problem is null && bodyText.Length > 0 ? Truncate(bodyText) : null),
            instance: Str("instance"),
            traceId: Str("trace_id"),
            code: Str("error"),
            errors: errors,
            variableErrors: variableErrors,
            headers: response.Headers,
            body: string.IsNullOrEmpty(bodyText) ? null : bodyText);
    }

    internal static string Truncate(string text) => text.Length <= 500 ? text : text[..500];

    private static string BuildMessage(int status, string type, string? title, string? detail)
    {
        var head = status > 0 ? $"{status} {title ?? type}" : title ?? type;
        return detail is null ? head : $"{head}: {detail}";
    }
}
