using System.Text.Json.Serialization;

namespace Pinga;

/// <summary>Configuração do cliente. Usada por <see cref="PingaClient"/> e por <c>AddPinga(...)</c>.</summary>
public sealed class PingaOptions
{
    /// <summary>URL padrão da API.</summary>
    public const string DefaultBaseUrl = "https://api.pinga.api.br";

    /// <summary>API key (<c>pg_live_...</c> ou <c>pg_test_...</c>). Sem ela, o SDK lê <c>PINGA_API_KEY</c> do ambiente.</summary>
    /// <remarks>Nunca serializada: <see cref="JsonIgnoreAttribute"/>.</remarks>
    [JsonIgnore]
    public string? ApiKey { get; set; }

    /// <summary>Padrão <c>https://api.pinga.api.br</c>, ou <c>PINGA_BASE_URL</c> do ambiente.</summary>
    public string? BaseUrl { get; set; }

    /// <summary>Retentativas automáticas por chamada (padrão 2). Só valem para operação idempotente.</summary>
    public int MaxRetries { get; set; } = 2;

    /// <summary>Tempo máximo de cada tentativa (padrão 30 s).</summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>Headers enviados em toda requisição.</summary>
    public IDictionary<string, string> DefaultHeaders { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Nunca mostra a API key.</summary>
    public override string ToString() => $"PingaOptions {{ BaseUrl = {BaseUrl ?? DefaultBaseUrl}, ApiKey = {(string.IsNullOrEmpty(ApiKey) ? "(ambiente)" : "***")} }}";
}

/// <summary>Opções de uma chamada.</summary>
public class RequestOptions
{
    /// <summary>
    /// Chave de idempotência desta chamada. Prefira uma derivada do seu domínio (ex.: <c>pedido-123-recibo</c>):
    /// ela protege também contra o reenvio do seu próprio processo. Sem ela, o SDK gera uma por chamada e
    /// reaproveita a mesma em todas as retentativas.
    /// </summary>
    public string? IdempotencyKey { get; set; }

    /// <summary>Sobrescreve <see cref="PingaOptions.MaxRetries"/> nesta chamada.</summary>
    public int? MaxRetries { get; set; }

    /// <summary>Sobrescreve <see cref="PingaOptions.Timeout"/> nesta chamada (por tentativa).</summary>
    public TimeSpan? Timeout { get; set; }

    /// <summary>Headers extras desta chamada.</summary>
    public IDictionary<string, string>? Headers { get; set; }
}
