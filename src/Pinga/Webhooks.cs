using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Pinga;

/// <summary>Por que a assinatura de um webhook não confere.</summary>
public enum WebhookVerificationFailure
{
    /// <summary>Header <c>X-Webhook-Signature</c> ausente.</summary>
    MissingSignature,
    /// <summary>Header malformado: esperado <c>t=&lt;unix&gt;,v1=&lt;hex&gt;</c>.</summary>
    MalformedSignature,
    /// <summary>Timestamp fora da tolerância (possível replay).</summary>
    TimestampOutOfTolerance,
    /// <summary>Assinatura não confere com nenhum dos segredos.</summary>
    SignatureMismatch,
}

/// <summary>A assinatura não confere. <see cref="Reason"/> diz por quê; nunca carrega o segredo.</summary>
public sealed class PingaWebhookVerificationException : Exception
{
    public WebhookVerificationFailure Reason { get; }

    public PingaWebhookVerificationException(WebhookVerificationFailure reason) : base(MessageFor(reason)) => Reason = reason;

    private static string MessageFor(WebhookVerificationFailure reason) => reason switch
    {
        WebhookVerificationFailure.MissingSignature => "Header X-Webhook-Signature ausente",
        WebhookVerificationFailure.MalformedSignature => "Header X-Webhook-Signature malformado: esperado t=<unix>,v1=<hex>",
        WebhookVerificationFailure.TimestampOutOfTolerance => "Timestamp da assinatura fora da tolerância (possível replay)",
        _ => "Assinatura não confere com nenhum dos segredos",
    };
}

/// <summary>
/// Verificação de <c>X-Webhook-Signature</c> (<c>t=&lt;unix&gt;,v1=&lt;hmac-sha256 hex&gt;</c>). A assinatura é o
/// HMAC-SHA256 de <c>{t}.{corpo bruto}</c> com o segredo do webhook; a comparação é em tempo constante.
/// </summary>
/// <remarks>
/// Passe sempre o <b>corpo bruto</b>, exatamente como chegou: JSON re-serializado não confere. Durante uma
/// rotação de segredo, passe o novo e o antigo: a rotação não tem janela de graça no servidor.
/// </remarks>
public static class PingaWebhook
{
    /// <summary>Nome do header da assinatura.</summary>
    public const string SignatureHeader = "X-Webhook-Signature";

    /// <summary>Tolerância padrão entre o <c>t</c> da assinatura e o relógio local: 5 minutos.</summary>
    public static readonly TimeSpan DefaultTolerance = TimeSpan.FromMinutes(5);

    /// <summary><c>true</c> se a assinatura confere com algum dos segredos dentro da tolerância.</summary>
    public static bool Verify(ReadOnlySpan<byte> payload, string? signature, IReadOnlyCollection<string> secrets, TimeSpan? tolerance = null, DateTimeOffset? now = null) =>
        Check(payload, signature, secrets, tolerance, now) is null;

    /// <inheritdoc cref="Verify(ReadOnlySpan{byte}, string?, IReadOnlyCollection{string}, TimeSpan?, DateTimeOffset?)"/>
    public static bool Verify(string payload, string? signature, IReadOnlyCollection<string> secrets, TimeSpan? tolerance = null, DateTimeOffset? now = null) =>
        Verify(Encoding.UTF8.GetBytes(payload), signature, secrets, tolerance, now);

    /// <inheritdoc cref="Verify(ReadOnlySpan{byte}, string?, IReadOnlyCollection{string}, TimeSpan?, DateTimeOffset?)"/>
    public static bool Verify(string payload, string? signature, string secret, TimeSpan? tolerance = null, DateTimeOffset? now = null) =>
        Verify(payload, signature, [secret], tolerance, now);

    /// <summary>Verifica a assinatura e devolve o evento. Lança <see cref="PingaWebhookVerificationException"/> quando não confere.</summary>
    public static WebhookEvent ConstructEvent(ReadOnlySpan<byte> payload, string? signature, IReadOnlyCollection<string> secrets, TimeSpan? tolerance = null, DateTimeOffset? now = null)
    {
        if (Check(payload, signature, secrets, tolerance, now) is { } failure) throw new PingaWebhookVerificationException(failure);
        return JsonSerializer.Deserialize<WebhookEvent>(payload, PingaJson.Options)
            ?? throw new JsonException("Corpo do webhook vazio.");
    }

    /// <inheritdoc cref="ConstructEvent(ReadOnlySpan{byte}, string?, IReadOnlyCollection{string}, TimeSpan?, DateTimeOffset?)"/>
    public static WebhookEvent ConstructEvent(string payload, string? signature, IReadOnlyCollection<string> secrets, TimeSpan? tolerance = null, DateTimeOffset? now = null) =>
        ConstructEvent(Encoding.UTF8.GetBytes(payload), signature, secrets, tolerance, now);

    /// <inheritdoc cref="ConstructEvent(ReadOnlySpan{byte}, string?, IReadOnlyCollection{string}, TimeSpan?, DateTimeOffset?)"/>
    public static WebhookEvent ConstructEvent(string payload, string? signature, string secret, TimeSpan? tolerance = null, DateTimeOffset? now = null) =>
        ConstructEvent(payload, signature, [secret], tolerance, now);

    /// <summary>
    /// Lê o corpo bruto de um <see cref="Stream"/> (ex.: <c>HttpRequest.Body</c> no ASP.NET Core), verifica e
    /// devolve o evento.
    /// </summary>
    /// <example>
    /// <code>
    /// app.MapPost("/webhooks/pinga", async (HttpRequest request) =>
    /// {
    ///     try
    ///     {
    ///         var evt = await PingaWebhook.ConstructEventAsync(request.Body, request.Headers[PingaWebhook.SignatureHeader], [secret]);
    ///         return Results.NoContent();
    ///     }
    ///     catch (PingaWebhookVerificationException) { return Results.BadRequest(); }
    /// });
    /// </code>
    /// </example>
    public static async Task<WebhookEvent> ConstructEventAsync(Stream body, string? signature, IReadOnlyCollection<string> secrets, TimeSpan? tolerance = null, DateTimeOffset? now = null, CancellationToken cancellationToken = default)
    {
        using var buffer = new MemoryStream();
        await body.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
        return ConstructEvent(buffer.ToArray(), signature, secrets, tolerance, now);
    }

    /// <summary>Monta o valor de <c>X-Webhook-Signature</c> para um corpo. Útil em testes do seu endpoint.</summary>
    public static string Sign(ReadOnlySpan<byte> payload, string secret, DateTimeOffset timestamp)
    {
        var t = timestamp.ToUnixTimeSeconds();
        return $"t={t.ToString(CultureInfo.InvariantCulture)},v1={Convert.ToHexString(Hmac(secret, t, payload)).ToLowerInvariant()}";
    }

    /// <inheritdoc cref="Sign(ReadOnlySpan{byte}, string, DateTimeOffset)"/>
    public static string Sign(string payload, string secret, DateTimeOffset timestamp) => Sign(Encoding.UTF8.GetBytes(payload), secret, timestamp);

    private static WebhookVerificationFailure? Check(ReadOnlySpan<byte> payload, string? signature, IReadOnlyCollection<string> secrets, TimeSpan? tolerance, DateTimeOffset? now)
    {
        if (string.IsNullOrEmpty(signature)) return WebhookVerificationFailure.MissingSignature;
        if (!TryParse(signature, out var timestamp, out var signatures)) return WebhookVerificationFailure.MalformedSignature;

        var nowSeconds = (now ?? DateTimeOffset.UtcNow).ToUnixTimeMilliseconds() / 1000.0;
        if (Math.Abs(nowSeconds - timestamp) > (tolerance ?? DefaultTolerance).TotalSeconds) return WebhookVerificationFailure.TimestampOutOfTolerance;

        var usable = secrets.Where(s => !string.IsNullOrEmpty(s)).ToList();
        if (usable.Count == 0) throw new ArgumentException("Nenhum segredo de webhook informado.", nameof(secrets));

        // Confere todas as combinações em vez de parar na primeira, para o tempo não depender de qual
        // segredo (ou qual v1) bateu.
        var matched = false;
        foreach (var secret in usable)
        {
            var expected = Hmac(secret, timestamp, payload);
            foreach (var candidate in signatures)
            {
                matched |= CryptographicOperations.FixedTimeEquals(expected, candidate);
            }
        }
        return matched ? null : WebhookVerificationFailure.SignatureMismatch;
    }

    private static byte[] Hmac(string secret, long timestamp, ReadOnlySpan<byte> payload)
    {
        var prefix = Encoding.UTF8.GetBytes(timestamp.ToString(CultureInfo.InvariantCulture) + ".");
        var signed = new byte[prefix.Length + payload.Length];
        prefix.CopyTo(signed, 0);
        payload.CopyTo(signed.AsSpan(prefix.Length));
        return HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), signed);
    }

    /// <summary>Lê <c>t=&lt;unix&gt;,v1=&lt;hex&gt;[,v1=&lt;hex&gt;...]</c>. Esquemas desconhecidos (<c>v2=</c>) são ignorados.</summary>
    private static bool TryParse(string header, out long timestamp, out List<byte[]> signatures)
    {
        timestamp = 0;
        var hasTimestamp = false;
        signatures = [];
        foreach (var part in header.Split(','))
        {
            var index = part.IndexOf('=');
            if (index < 0) continue;
            var key = part[..index].Trim();
            var value = part[(index + 1)..].Trim();
            if (key == "t" && value.Length > 0 && value.All(char.IsAsciiDigit) && long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var t))
            {
                timestamp = t;
                hasTimestamp = true;
            }
            else if (key == "v1" && value.Length == 64 && value.All(char.IsAsciiHexDigit))
            {
                signatures.Add(Convert.FromHexString(value));
            }
        }
        return hasTimestamp && signatures.Count > 0;
    }
}

/// <summary>Envelope comum a todo evento de webhook. Campos novos podem aparecer a qualquer momento.</summary>
public sealed class WebhookEvent : PingaObject
{
    public string Id { get; init; } = "";
    /// <summary>Ex.: <c>email.delivered</c>, <c>email.bounced</c>, <c>test</c>. Trate tipo desconhecido com tolerância.</summary>
    public string Type { get; init; } = "";
    public DateTimeOffset CreatedAt { get; init; }
    public string? ApiVersion { get; init; }
    public WebhookEventData Data { get; init; } = new();
}

public sealed class WebhookEventData : PingaObject
{
    public WebhookDelivery? Delivery { get; init; }
    public WebhookEventDetail? Event { get; init; }
}

public sealed class WebhookEventDetail : PingaObject
{
    public string Id { get; init; } = "";
    public string Type { get; init; } = "";
    public DateTimeOffset OccurredAt { get; init; }
    public string? ProviderEventId { get; init; }
    public Dictionary<string, string>? Data { get; init; }
    public string? Channel { get; init; }
}

public sealed class WebhookDelivery : PingaObject
{
    public string Id { get; init; } = "";
    public string Status { get; init; } = "";
    public string? Channel { get; init; }
    public string? FromAddress { get; init; }
    public string? FromName { get; init; }
    public string? Subject { get; init; }
    public EmailAddress? Recipient { get; init; }
    public DeliveryTemplate? Template { get; init; }
    public WebhookNotificationType? NotificationType { get; init; }
    public string? FailureReason { get; init; }
    public Dictionary<string, string>? Metadata { get; init; }
    public DateTimeOffset? CreatedAt { get; init; }
    public DateTimeOffset? SentAt { get; init; }
}

public sealed class WebhookNotificationType : PingaObject
{
    public string Id { get; init; } = "";
    public string Slug { get; init; } = "";
}
