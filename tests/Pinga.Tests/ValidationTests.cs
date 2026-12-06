using System.Text.Json;

namespace Pinga.Tests;

public class ValidationTests
{
    [Fact]
    public void ApiKey_nao_sai_no_json_das_opcoes()
    {
        var json = JsonSerializer.Serialize(new PingaOptions { ApiKey = TestClient.ApiKey, BaseUrl = "https://api.test" });
        Assert.DoesNotContain(TestClient.ApiKey, json);
        Assert.DoesNotContain("ApiKey", json);
        Assert.DoesNotContain(TestClient.ApiKey, JsonSerializer.Serialize(new PingaOptions { ApiKey = TestClient.ApiKey }, PingaJson.Options));
    }

    [Theory]
    [InlineData("pg_test_segredosegredo\n")]
    [InlineData("pg_test_segredo segredo")]
    [InlineData("pg_test_segredosegredo\r\nX-Injetado: 1")]
    [InlineData("sk_live_segredosegredo")]
    [InlineData("pg_live_curta")]
    public void ApiKey_invalida_e_recusada_sem_aparecer_na_mensagem(string key)
    {
        var error = Assert.Throws<ArgumentException>(() => new PingaClient(new HttpClient(), new PingaOptions { ApiKey = key, BaseUrl = "https://api.test" }));
        Assert.DoesNotContain(key.Trim(), error.ToString());
        Assert.DoesNotContain("segredo", error.ToString());
    }

    [Theory]
    [InlineData("https://api.pinga.api.br", "https://api.pinga.api.br")]
    [InlineData("https://api.test/base/", "https://api.test/base")]
    [InlineData("http://localhost:8080", "http://localhost:8080")]
    [InlineData("http://127.0.0.1:8080/", "http://127.0.0.1:8080")]
    [InlineData("http://[::1]:8080", "http://[::1]:8080")]
    public void BaseUrl_valida(string raw, string expected) =>
        Assert.Equal(expected, new PingaClient(new HttpClient(), new PingaOptions { ApiKey = TestClient.ApiKey, BaseUrl = raw }).BaseUrl);

    [Theory]
    [InlineData("http://api.pinga.api.br")]
    [InlineData("ftp://api.test")]
    [InlineData("api.pinga.api.br")]
    [InlineData("https://user:senha@api.test")]
    [InlineData("https://api.test/?x=1")]
    [InlineData("http://localhost.evil.com")]
    public void BaseUrl_invalida_e_recusada(string raw)
    {
        var error = Assert.Throws<ArgumentException>(() => new PingaClient(new HttpClient(), new PingaOptions { ApiKey = TestClient.ApiKey, BaseUrl = raw }));
        Assert.DoesNotContain(TestClient.ApiKey, error.ToString());
        Assert.DoesNotContain("senha", error.ToString());
    }

    [Fact]
    public void Retry_After_negativo_vira_zero() =>
        Assert.Equal(TimeSpan.Zero, HttpCore.ParseRetryAfter(new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(-5)), DateTimeOffset.UtcNow));
}
