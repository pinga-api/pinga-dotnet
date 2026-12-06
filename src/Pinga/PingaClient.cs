using System.Reflection;

namespace Pinga;

/// <summary>
/// Cliente da API da Pinga.
/// </summary>
/// <example>
/// <code>
/// var pinga = new PingaClient(); // lê PINGA_API_KEY
/// await pinga.Emails.SendAsync(new SendEmailRequest { ... });
/// await foreach (var delivery in pinga.Deliveries.List(new() { Status = "bounced" })) { ... }
/// </code>
/// Com injeção de dependência, use <c>services.AddPinga(...)</c> e receba <see cref="PingaClient"/> no construtor.
/// </example>
public sealed class PingaClient
{
    /// <summary>Versão do SDK. Mantida em sincronia com o .csproj por um teste.</summary>
    public const string Version = "0.1.0";

    /// <summary><c>User-Agent</c> enviado em toda requisição.</summary>
    public static readonly string UserAgent = $"pinga-dotnet/{Version} (.NET {Environment.Version})";

    // Um handler compartilhado para o cliente criado sem DI: evita esgotar sockets e respeita trocas de DNS.
    private static readonly Lazy<HttpClient> SharedHttpClient = new(() => new HttpClient(new SocketsHttpHandler
    {
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
    })
    {
        Timeout = System.Threading.Timeout.InfiniteTimeSpan,
    });

    internal HttpCore Core { get; }

    public EmailsResource Emails { get; }
    public NotificationsResource Notifications { get; }
    public TemplatesResource Templates { get; }
    public DeliveriesResource Deliveries { get; }
    public WebhooksResource Webhooks { get; }
    public SuppressionsResource Suppressions { get; }

    /// <summary>URL base efetiva (sem barra final).</summary>
    public string BaseUrl => Core.BaseUrl;

    /// <summary>Cria o cliente com um <see cref="HttpClient"/> compartilhado. Sem opções, lê <c>PINGA_API_KEY</c>.</summary>
    public PingaClient(PingaOptions? options = null) : this(SharedHttpClient.Value, options ?? new PingaOptions()) { }

    /// <summary>Atalho para <c>new PingaClient(new PingaOptions { ApiKey = apiKey })</c>.</summary>
    public PingaClient(string apiKey) : this(new PingaOptions { ApiKey = apiKey }) { }

    /// <summary>
    /// Cria o cliente sobre um <see cref="HttpClient"/> seu (ex.: de <c>IHttpClientFactory</c>). O timeout por
    /// tentativa é o de <see cref="PingaOptions.Timeout"/>; deixe o <c>HttpClient.Timeout</c> maior ou infinito.
    /// </summary>
    public PingaClient(HttpClient httpClient, PingaOptions options)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(options);
        Core = new HttpCore(httpClient, options);
        Emails = new EmailsResource(Core);
        Notifications = new NotificationsResource(Core);
        Templates = new TemplatesResource(Core);
        Deliveries = new DeliveriesResource(Core);
        Webhooks = new WebhooksResource(Core);
        Suppressions = new SuppressionsResource(Core);
    }

    /// <summary>Não mostra a API key.</summary>
    public override string ToString() => $"PingaClient {{ BaseUrl = {BaseUrl} }}";
}
