using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Pinga;

/// <summary>Argumentos de uma chamada: parâmetros de path, query, corpo e opções.</summary>
internal sealed class CallArgs
{
    public IReadOnlyDictionary<string, object>? Path { get; init; }
    /// <summary>Objeto serializado em snake_case e achatado em parâmetros de query. Nulos são omitidos.</summary>
    public object? Query { get; init; }
    public object? Body { get; init; }
    public RequestOptions? Options { get; init; }
}

/// <summary>Transporte do SDK: autenticação, idempotência, retentativa, timeout e erros.</summary>
internal sealed partial class HttpCore
{
    internal const string IdempotencyInProgress = "https://pinga.api.br/errors/idempotency-in-progress";
    private static readonly TimeSpan BaseDelay = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan MaxDelay = TimeSpan.FromSeconds(8);
    /// <summary><c>Retry-After</c> acima disso não é esperado: o erro sobe para o chamador decidir.</summary>
    internal static readonly TimeSpan MaxRetryAfter = TimeSpan.FromSeconds(60);

    private readonly HttpClient _http;
    private readonly string _apiKey;
    private readonly int _maxRetries;
    private readonly TimeSpan _timeout;
    private readonly IReadOnlyDictionary<string, string> _defaultHeaders;

    /// <summary>Espera entre tentativas. Substituível nos testes.</summary>
    internal Func<TimeSpan, CancellationToken, Task> Delay { get; set; } = Task.Delay;

    public string BaseUrl { get; }

    public HttpCore(HttpClient http, PingaOptions options)
    {
        _http = http;
        var apiKey = string.IsNullOrEmpty(options.ApiKey) ? ReadEnv("PINGA_API_KEY") : options.ApiKey;
        if (string.IsNullOrEmpty(apiKey))
        {
            throw new InvalidOperationException("API key ausente: passe ApiKey nas opções do cliente ou defina PINGA_API_KEY.");
        }
        // Sem espaço, quebra de linha ou caractere de controle: a chave vai num header.
        if (!ApiKeyFormat().IsMatch(apiKey))
        {
            throw new ArgumentException("API key em formato inválido: esperado pg_live_... ou pg_test_..., sem espaços.", nameof(options));
        }
        _apiKey = apiKey;
        BaseUrl = ValidateBaseUrl(string.IsNullOrEmpty(options.BaseUrl) ? ReadEnv("PINGA_BASE_URL") ?? PingaOptions.DefaultBaseUrl : options.BaseUrl);
        _maxRetries = Math.Max(0, options.MaxRetries);
        _timeout = options.Timeout;
        _defaultHeaders = new Dictionary<string, string>(options.DefaultHeaders, StringComparer.OrdinalIgnoreCase);
    }

    public async Task<T> RequestAsync<T>(string operationId, CallArgs args, CancellationToken cancellationToken)
    {
        var text = await SendAsync(operationId, args, cancellationToken).ConfigureAwait(false);
        if (text is null) return default!;
        try
        {
            return JsonSerializer.Deserialize<T>(text, PingaJson.Options)!;
        }
        catch (JsonException ex)
        {
            throw new PingaException(200, SdkErrorType.InvalidResponse, "Resposta da API não é JSON válido", body: PingaException.Truncate(text), innerException: ex);
        }
    }

    public Task RequestAsync(string operationId, CallArgs args, CancellationToken cancellationToken) =>
        SendAsync(operationId, args, cancellationToken);

    /// <summary>Listagem paginada: cada página é uma chamada com o cursor da anterior.</summary>
    public PageEnumerable<T> Paginate<T>(string operationId, CallArgs args)
    {
        var query = QueryToDictionary(args.Query);
        query.TryGetValue("cursor", out var first);
        query.Remove("cursor");
        return new PageEnumerable<T>(
            (cursor, ct) =>
            {
                var pageQuery = new Dictionary<string, List<string>>(query);
                if (cursor is not null) pageQuery["cursor"] = [cursor];
                return RequestAsync<CursorPage<T>>(operationId, new CallArgs { Path = args.Path, Query = pageQuery, Options = args.Options }, ct);
            },
            first?.FirstOrDefault());
    }

    private async Task<string?> SendAsync(string operationId, CallArgs args, CancellationToken cancellationToken)
    {
        if (!Operations.All.TryGetValue(operationId, out var spec))
        {
            throw new ArgumentException($"Operação desconhecida: {operationId}", nameof(operationId));
        }
        var options = args.Options ?? new RequestOptions();
        if (options.IdempotencyKey is not null && !spec.Idempotent)
        {
            throw new ArgumentException($"A operação {operationId} não aceita Idempotency-Key.", nameof(args));
        }

        var url = BuildUrl(spec.Path, args.Path, args.Query);
        // Uma chave por chamada lógica, decidida antes do laço: toda retentativa reusa a mesma, e é isso
        // que impede o reenvio de virar um segundo email.
        var idempotencyKey = spec.Idempotent ? options.IdempotencyKey ?? Guid.NewGuid().ToString() : null;
        var body = args.Body is null ? null : JsonSerializer.Serialize(args.Body, args.Body.GetType(), PingaJson.Options);

        var retryable = spec.Method == "GET" || spec.Idempotent;
        var maxRetries = retryable ? Math.Max(0, options.MaxRetries ?? _maxRetries) : 0;
        var timeout = options.Timeout ?? _timeout;

        for (var attempt = 0; ; attempt++)
        {
            var canRetry = attempt < maxRetries;
            using var request = BuildRequest(spec.Method, url, options, idempotencyKey, body);
            HttpResponseMessage response;
            try
            {
                response = await SendWithTimeoutAsync(request, timeout, cancellationToken).ConfigureAwait(false);
            }
            catch (PingaException) when (canRetry)
            {
                await WaitAsync(Backoff(attempt), cancellationToken).ConfigureAwait(false);
                continue;
            }

            using (response)
            {
                var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                if (response.IsSuccessStatusCode)
                {
                    if (response.StatusCode == HttpStatusCode.NoContent || text.Length == 0) return null;
                    if (!IsJson(text))
                    {
                        throw new PingaException((int)response.StatusCode, SdkErrorType.InvalidResponse, "Resposta da API não é JSON válido",
                            headers: response.Headers, body: PingaException.Truncate(text));
                    }
                    return text;
                }

                var error = PingaException.FromResponse(response, text);
                if (canRetry && ShouldRetry(error))
                {
                    var retryAfter = ParseRetryAfter(response.Headers.RetryAfter, DateTimeOffset.UtcNow);
                    if (retryAfter is null || retryAfter <= MaxRetryAfter)
                    {
                        await WaitAsync(retryAfter ?? Backoff(attempt), cancellationToken).ConfigureAwait(false);
                        continue;
                    }
                }
                throw error;
            }
        }
    }

    private HttpRequestMessage BuildRequest(string method, string url, RequestOptions options, string? idempotencyKey, string? body)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), url);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.TryAddWithoutValidation("User-Agent", PingaClient.UserAgent);
        foreach (var (name, value) in _defaultHeaders) SetHeader(request, name, value);
        if (options.Headers is not null)
        {
            foreach (var (name, value) in options.Headers) SetHeader(request, name, value);
        }
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
        if (idempotencyKey is not null) SetHeader(request, "Idempotency-Key", idempotencyKey);
        if (body is not null) request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        return request;
    }

    private static void SetHeader(HttpRequestMessage request, string name, string value)
    {
        request.Headers.Remove(name);
        request.Headers.TryAddWithoutValidation(name, value);
    }

    private async Task<HttpResponseMessage> SendWithTimeoutAsync(HttpRequestMessage request, TimeSpan timeout, CancellationToken cancellationToken)
    {
        // Cancelamento pedido pelo chamador segue a convenção do .NET: OperationCanceledException
        // com o token dele, para `catch (OperationCanceledException)` de BackgroundService e filas
        // reconhecer o desligamento. Só o timeout do próprio SDK vira PingaException.
        cancellationToken.ThrowIfCancellationRequested();
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (timeout != System.Threading.Timeout.InfiniteTimeSpan) cts.CancelAfter(timeout);
        try
        {
            var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cts.Token).ConfigureAwait(false);
            // O corpo também conta no timeout da tentativa.
            await response.Content.LoadIntoBufferAsync().WaitAsync(cts.Token).ConfigureAwait(false);
            return response;
        }
        catch (OperationCanceledException ex) when (cancellationToken.IsCancellationRequested)
        {
            throw Cancelled(ex, cancellationToken);
        }
        catch (OperationCanceledException ex)
        {
            throw new PingaException(0, SdkErrorType.Timeout, $"Sem resposta em {timeout.TotalMilliseconds:0} ms", innerException: ex);
        }
        catch (HttpRequestException ex)
        {
            throw new PingaException(0, SdkErrorType.Connection, "Falha de conexão com a API", detail: ex.Message, innerException: ex);
        }
    }

    private async Task WaitAsync(TimeSpan delay, CancellationToken cancellationToken)
    {
        try
        {
            await Delay(delay, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException ex)
        {
            throw Cancelled(ex, cancellationToken);
        }
    }

    private static OperationCanceledException Cancelled(Exception inner, CancellationToken cancellationToken) =>
        new("Requisição cancelada pelo chamador.", inner, cancellationToken);

    internal static bool ShouldRetry(PingaException error)
    {
        if (error.Status == 429 || error.Status >= 500) return true;
        // A primeira tentativa com esta chave ainda está em andamento no servidor: esperar e repetir
        // devolve a resposta dela, sem segundo efeito.
        return error.Status == 409 && error.Type == IdempotencyInProgress;
    }

    /// <summary>Backoff exponencial com jitter: metade fixa, metade aleatória.</summary>
    internal static TimeSpan Backoff(int attempt)
    {
        var ceiling = Math.Min(MaxDelay.TotalMilliseconds, BaseDelay.TotalMilliseconds * Math.Pow(2, attempt));
        return TimeSpan.FromMilliseconds(ceiling / 2 + Random.Shared.NextDouble() * (ceiling / 2));
    }

    /// <summary><c>Retry-After</c> em segundos ou como data HTTP.</summary>
    internal static TimeSpan? ParseRetryAfter(RetryConditionHeaderValue? header, DateTimeOffset now)
    {
        if (header is null) return null;
        if (header.Delta is { } delta) return delta < TimeSpan.Zero ? TimeSpan.Zero : delta;
        if (header.Date is { } date) return date > now ? date - now : TimeSpan.Zero;
        return null;
    }

    internal string BuildUrl(string template, IReadOnlyDictionary<string, object>? pathParams, object? query)
    {
        var path = PathParam().Replace(template, match =>
        {
            var name = match.Groups[1].Value;
            if (pathParams is null || !pathParams.TryGetValue(name, out var value) || value is null || value.ToString() is not { Length: > 0 } text)
            {
                throw new ArgumentException($"Parâmetro de path ausente: {name}");
            }
            return Uri.EscapeDataString(Convert.ToString(value, CultureInfo.InvariantCulture)!);
        });

        var pairs = QueryToDictionary(query);
        var qs = string.Join("&", pairs.SelectMany(kv => kv.Value.Select(v => $"{Uri.EscapeDataString(kv.Key)}={Uri.EscapeDataString(v)}")));
        return qs.Length == 0 ? BaseUrl + path : $"{BaseUrl}{path}?{qs}";
    }

    /// <summary>Serializa o objeto de query em snake_case e achata: nulo some, lista repete a chave.</summary>
    internal static Dictionary<string, List<string>> QueryToDictionary(object? query)
    {
        var result = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        if (query is null) return result;
        if (query is Dictionary<string, List<string>> ready)
        {
            foreach (var (k, v) in ready) result[k] = [.. v];
            return result;
        }
        var element = JsonSerializer.SerializeToElement(query, query.GetType(), PingaJson.Options);
        if (element.ValueKind != JsonValueKind.Object) throw new ArgumentException("Parâmetros de query precisam ser um objeto.");
        foreach (var property in element.EnumerateObject())
        {
            var values = new List<string>();
            if (property.Value.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in property.Value.EnumerateArray()) AddScalar(values, item);
            }
            else
            {
                AddScalar(values, property.Value);
            }
            if (values.Count > 0) result[property.Name] = values;
        }
        return result;
    }

    private static void AddScalar(List<string> values, JsonElement value)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.Null or JsonValueKind.Undefined:
                return;
            case JsonValueKind.String:
                values.Add(value.GetString()!);
                return;
            case JsonValueKind.True:
                values.Add("true");
                return;
            case JsonValueKind.False:
                values.Add("false");
                return;
            case JsonValueKind.Number:
                values.Add(value.GetRawText());
                return;
            default:
                throw new ArgumentException("Parâmetro de query não pode ser objeto.");
        }
    }

    private static bool IsJson(string text)
    {
        try
        {
            using var _ = JsonDocument.Parse(text);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string? ReadEnv(string name) => Environment.GetEnvironmentVariable(name) is { Length: > 0 } v ? v : null;

    /// <summary>Exige https, exceto em loopback (stack local de desenvolvimento e E2E).</summary>
    internal static string ValidateBaseUrl(string raw)
    {
        if (!Uri.TryCreate(raw.Trim(), UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
            || !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
        {
            throw new ArgumentException("BaseUrl inválida: esperado uma URL absoluta https://, sem credenciais, query ou fragmento.");
        }
        if (uri.Scheme == Uri.UriSchemeHttp && !uri.IsLoopback)
        {
            throw new ArgumentException($"BaseUrl precisa de https (http só em loopback): {uri.Host}");
        }
        return uri.GetLeftPart(UriPartial.Path).TrimEnd('/');
    }

    // \z, não $: $ aceita uma quebra de linha final.
    [GeneratedRegex(@"\Apg_(?:live|test)_[A-Za-z0-9_-]{8,}\z")]
    private static partial Regex ApiKeyFormat();

    [GeneratedRegex(@"\{(\w+)\}")]
    private static partial Regex PathParam();
}
