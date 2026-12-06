using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Pinga;

/// <summary>Registro do <see cref="PingaClient"/> na injeção de dependência.</summary>
public static class PingaServiceCollectionExtensions
{
    /// <summary>Nome do <see cref="HttpClient"/> registrado em <c>IHttpClientFactory</c>.</summary>
    public const string HttpClientName = "Pinga";

    /// <summary>
    /// Registra <see cref="PingaClient"/> com um <see cref="HttpClient"/> nomeado de <c>IHttpClientFactory</c>.
    /// Devolve o <see cref="IHttpClientBuilder"/> para você acrescentar handlers (proxy, logging, etc.).
    /// </summary>
    /// <example>
    /// <code>
    /// builder.Services.AddPinga(o => o.ApiKey = builder.Configuration["Pinga:ApiKey"]);
    /// // ou, ligando a uma seção de configuração:
    /// builder.Services.AddPinga();
    /// builder.Services.Configure&lt;PingaOptions&gt;(builder.Configuration.GetSection("Pinga"));
    /// </code>
    /// </example>
    public static IHttpClientBuilder AddPinga(this IServiceCollection services, Action<PingaOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        var optionsBuilder = services.AddOptions<PingaOptions>();
        if (configure is not null) optionsBuilder.Configure(configure);

        services.AddTransient(sp =>
        {
            var http = sp.GetRequiredService<IHttpClientFactory>().CreateClient(HttpClientName);
            return new PingaClient(http, sp.GetRequiredService<IOptions<PingaOptions>>().Value);
        });

        // O timeout é por tentativa e fica com o SDK; o do HttpClient não pode cortar as retentativas.
        return services.AddHttpClient(HttpClientName, client => client.Timeout = Timeout.InfiniteTimeSpan);
    }
}
