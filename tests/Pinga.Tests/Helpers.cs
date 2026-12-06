using System.Net;
using System.Text;

namespace Pinga.Tests;

/// <summary>Requisição como o handler viu, com o corpo já lido.</summary>
internal sealed record Recorded(HttpMethod Method, Uri Uri, HttpRequestMessage Message, string? Body)
{
    public string? Header(string name) => Message.Headers.TryGetValues(name, out var v) ? string.Join(",", v) : null;
}

/// <summary>Handler de mentira: responde na ordem da fila e grava o que recebeu.</summary>
internal sealed class FakeHandler : HttpMessageHandler
{
    private readonly Queue<Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>> _responses = new();
    public List<Recorded> Requests { get; } = [];

    public FakeHandler Enqueue(HttpStatusCode status, string? body = null, Action<HttpResponseMessage>? configure = null)
    {
        _responses.Enqueue((_, _) =>
        {
            var response = new HttpResponseMessage(status);
            if (body is not null) response.Content = new StringContent(body, Encoding.UTF8, "application/json");
            configure?.Invoke(response);
            return Task.FromResult(response);
        });
        return this;
    }

    public FakeHandler EnqueueJson(string body) => Enqueue(HttpStatusCode.OK, body);

    public FakeHandler Enqueue(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
    {
        _responses.Enqueue(responder);
        return this;
    }

    public FakeHandler EnqueueThrow(Exception exception) => Enqueue((_, _) => Task.FromException<HttpResponseMessage>(exception));

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        Requests.Add(new Recorded(request.Method, request.RequestUri!, request, body));
        if (_responses.Count == 0) throw new InvalidOperationException($"Requisição inesperada: {request.Method} {request.RequestUri}");
        return await _responses.Dequeue()(request, cancellationToken);
    }
}

internal static class TestClient
{
    public const string ApiKey = "pg_test_segredosegredosegredo123";

    public static (PingaClient Client, FakeHandler Handler, List<TimeSpan> Delays) Create(Action<PingaOptions>? configure = null)
    {
        var handler = new FakeHandler();
        var options = new PingaOptions { ApiKey = ApiKey, BaseUrl = "https://api.test" };
        configure?.Invoke(options);
        var client = new PingaClient(new HttpClient(handler), options);
        var delays = new List<TimeSpan>();
        client.Core.Delay = (delay, _) =>
        {
            delays.Add(delay);
            return Task.CompletedTask;
        };
        return (client, handler, delays);
    }
}
