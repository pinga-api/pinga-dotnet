using System.Net;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Pinga.Tests;

/// <summary>Os exemplos do README, de ponta a ponta num servidor de teste: Minimal API, controller e DI.</summary>
public class AspNetCoreTests
{
    internal const string Secret = "whsec_aspnet";

    private static async Task<WebApplication> StartAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddControllers().AddApplicationPart(typeof(PingaWebhookController).Assembly);
        builder.Services.AddPinga(o =>
        {
            o.ApiKey = TestClient.ApiKey;
            o.BaseUrl = "https://api.test";
        });
        var app = builder.Build();

        // Minimal API
        app.MapPost("/webhooks/pinga", async (HttpRequest request) =>
        {
            try
            {
                var evt = await PingaWebhook.ConstructEventAsync(request.Body, request.Headers[PingaWebhook.SignatureHeader], [Secret]);
                return Results.Text(evt.Type);
            }
            catch (PingaWebhookVerificationException)
            {
                return Results.BadRequest();
            }
        });
        app.MapControllers();
        await app.StartAsync();
        return app;
    }

    [Theory]
    [InlineData("/webhooks/pinga")]
    [InlineData("/controller/webhooks/pinga")]
    public async Task Verifica_webhook(string route)
    {
        await using var app = await StartAsync();
        var http = app.GetTestClient();

        var signature = PingaWebhook.Sign(WebhookTests.Payload, Secret, DateTimeOffset.UtcNow);
        using var ok = new HttpRequestMessage(HttpMethod.Post, route) { Content = new StringContent(WebhookTests.Payload, Encoding.UTF8, "application/json") };
        ok.Headers.Add(PingaWebhook.SignatureHeader, signature);
        var response = await http.SendAsync(ok);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("email.delivered", await response.Content.ReadAsStringAsync());

        using var forged = new HttpRequestMessage(HttpMethod.Post, route) { Content = new StringContent(WebhookTests.Payload.Replace("d1", "d2"), Encoding.UTF8, "application/json") };
        forged.Headers.Add(PingaWebhook.SignatureHeader, signature);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.SendAsync(forged)).StatusCode);
    }

    [Fact]
    public async Task AddPinga_registra_o_cliente_sobre_IHttpClientFactory()
    {
        var handler = new FakeHandler().EnqueueJson("""{"id":"d1","status":"sent"}""");
        var services = new ServiceCollection();
        services.AddPinga(o =>
        {
            o.ApiKey = TestClient.ApiKey;
            o.BaseUrl = "https://api.test";
        }).ConfigurePrimaryHttpMessageHandler(() => handler);

        using var provider = services.BuildServiceProvider();
        var pinga = provider.GetRequiredService<PingaClient>();
        var delivery = await pinga.Deliveries.GetAsync("d1");

        Assert.Equal("sent", delivery.Status);
        Assert.Equal("https://api.test/v1/deliveries/d1", handler.Requests[0].Uri.ToString());
        var factory = provider.GetRequiredService<IHttpClientFactory>();
        Assert.Equal(Timeout.InfiniteTimeSpan, factory.CreateClient(PingaServiceCollectionExtensions.HttpClientName).Timeout);
    }
}

[Route("controller/webhooks/pinga")]
public sealed class PingaWebhookController : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Receive(CancellationToken cancellationToken)
    {
        try
        {
            var evt = await PingaWebhook.ConstructEventAsync(
                Request.Body, Request.Headers[PingaWebhook.SignatureHeader], [AspNetCoreTests.Secret], cancellationToken: cancellationToken);
            return Content(evt.Type);
        }
        catch (PingaWebhookVerificationException)
        {
            return BadRequest();
        }
    }
}
