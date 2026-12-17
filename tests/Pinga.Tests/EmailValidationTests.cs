using System.Net;

namespace Pinga.Tests;

/// <summary><c>Emails.ValidateAsync</c>: endereço recusável é retorno normal, não exceção.</summary>
public class EmailValidationTests
{
    [Theory]
    [InlineData("deliverable", null)]
    [InlineData("undeliverable", "undeliverable_domain")]
    [InlineData("unknown", null)]
    public async Task Devolve_o_resultado_tipado(string result, string? reason)
    {
        var (pinga, handler, _) = TestClient.Create();
        var reasonJson = reason is null ? "null" : $"\"{reason}\"";
        handler.EnqueueJson($$"""{"email":"ana@exemplo.com.br","result":"{{result}}","reason":{{reasonJson}},"suggestion":null}""");

        var validation = await pinga.Emails.ValidateAsync("ana@exemplo.com.br");

        Assert.Equal("ana@exemplo.com.br", validation.Email);
        Assert.Equal(result, validation.Result);
        Assert.Equal(reason, validation.Reason);
        Assert.Null(validation.Suggestion);
    }

    [Fact]
    public async Task Typo_traz_a_sugestao()
    {
        var (pinga, handler, _) = TestClient.Create();
        handler.EnqueueJson("""{"email":"ana@gmial.com","result":"undeliverable","reason":"likely_typo","suggestion":"ana@gmail.com"}""");

        var validation = await pinga.Emails.ValidateAsync("ana@gmial.com");

        Assert.Equal(EmailValidationResult.Undeliverable, validation.Result);
        Assert.Equal(EmailValidationReason.LikelyTypo, validation.Reason);
        Assert.Equal("ana@gmail.com", validation.Suggestion);
    }

    [Fact]
    public async Task Resultado_desconhecido_nao_lanca()
    {
        var (pinga, handler, _) = TestClient.Create();
        handler.EnqueueJson("""{"email":"ana@exemplo.com.br","result":"risky","reason":"catch_all","suggestion":null,"score":0.4}""");

        var validation = await pinga.Emails.ValidateAsync("ana@exemplo.com.br");

        Assert.Equal("risky", validation.Result);
        Assert.Equal("catch_all", validation.Reason);
        Assert.True(validation.AdditionalProperties!.ContainsKey("score"));
    }

    [Fact]
    public async Task Manda_so_o_email_e_sem_Idempotency_Key()
    {
        var (pinga, handler, _) = TestClient.Create();
        handler.EnqueueJson("""{"email":"ana@exemplo.com.br","result":"deliverable","reason":null,"suggestion":null}""");

        await pinga.Emails.ValidateAsync("ana@exemplo.com.br");

        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("/v1/emails/validate", request.Uri.AbsolutePath);
        Assert.Equal("""{"email":"ana@exemplo.com.br"}""", request.Body);
        Assert.Null(request.Header("Idempotency-Key"));
    }

    [Fact]
    public async Task Request_malformada_vira_PingaException()
    {
        var (pinga, handler, _) = TestClient.Create();
        handler.Enqueue((HttpStatusCode)422, """
            {"type":"https://pinga.api.br/errors/validation","title":"Requisição inválida","status":422,
             "errors":{"email":["obrigatório"]}}
            """);

        var error = await Assert.ThrowsAsync<PingaException>(() => pinga.Emails.ValidateAsync(""));

        Assert.Equal(422, error.Status);
        Assert.Equal("https://pinga.api.br/errors/validation", error.Type);
        Assert.Equal("obrigatório", error.Errors!.Value.GetProperty("email")[0].GetString());
        Assert.Single(handler.Requests);
    }
}
