using System.Text;

namespace Pinga.Tests;

public class WebhookTests
{
    private const string Secret = "whsec_teste_segredo";
    private const string OldSecret = "whsec_antigo";
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);

    internal const string Payload = """{"id":"evt_1","type":"email.delivered","created_at":"2026-12-05T12:00:00Z","data":{"delivery":{"id":"d1","status":"delivered","recipient":{"email":"ana@x"},"campo_novo":true},"event":null},"extra":1}""";

    [Fact]
    public void Assinatura_valida_devolve_o_evento()
    {
        var signature = PingaWebhook.Sign(Payload, Secret, Now);
        var evt = PingaWebhook.ConstructEvent(Payload, signature, [Secret], now: Now);
        Assert.Equal("email.delivered", evt.Type);
        Assert.Equal("d1", evt.Data.Delivery!.Id);
        Assert.Equal("ana@x", evt.Data.Delivery.Recipient!.Email);
        Assert.True(PingaWebhook.Verify(Payload, signature, Secret, now: Now));
    }

    [Fact]
    public void Formato_e_hmac_sha256_hex_de_t_ponto_corpo()
    {
        // Vetor calculado à parte: HMAC-SHA256("segredo", "1700000000.{}")
        using var hmac = new System.Security.Cryptography.HMACSHA256(Encoding.UTF8.GetBytes("segredo"));
        var expected = Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes("1700000000.{}"))).ToLowerInvariant();
        Assert.Equal($"t=1700000000,v1={expected}", PingaWebhook.Sign("{}", "segredo", DateTimeOffset.FromUnixTimeSeconds(1700000000)));
    }

    [Fact]
    public void Corpo_alterado_nao_confere()
    {
        var signature = PingaWebhook.Sign(Payload, Secret, Now);
        var error = Assert.Throws<PingaWebhookVerificationException>(() => PingaWebhook.ConstructEvent(Payload + " ", signature, [Secret], now: Now));
        Assert.Equal(WebhookVerificationFailure.SignatureMismatch, error.Reason);
        Assert.DoesNotContain(Secret, error.Message);
    }

    [Fact]
    public void Segredo_errado_nao_confere() =>
        Assert.False(PingaWebhook.Verify(Payload, PingaWebhook.Sign(Payload, Secret, Now), "whsec_outro", now: Now));

    [Fact]
    public void Aceita_mais_de_um_segredo_durante_a_rotacao()
    {
        var signedWithOld = PingaWebhook.Sign(Payload, OldSecret, Now);
        Assert.True(PingaWebhook.Verify(Payload, signedWithOld, [Secret, OldSecret], now: Now));
        Assert.False(PingaWebhook.Verify(Payload, signedWithOld, [Secret], now: Now));
    }

    [Fact]
    public void Aceita_mais_de_um_v1_e_ignora_esquemas_desconhecidos()
    {
        var good = PingaWebhook.Sign(Payload, Secret, Now).Split(",v1=")[1];
        var header = $"t={Now.ToUnixTimeSeconds()},v2=zzz,v1={new string('0', 64)},v1={good}";
        Assert.True(PingaWebhook.Verify(Payload, header, Secret, now: Now));
    }

    [Theory]
    [InlineData(301, false)]
    [InlineData(-301, false)]
    [InlineData(299, true)]
    [InlineData(-299, true)]
    public void Tolerancia_de_5_minutos(int offsetSeconds, bool ok)
    {
        var signature = PingaWebhook.Sign(Payload, Secret, Now);
        Assert.Equal(ok, PingaWebhook.Verify(Payload, signature, Secret, now: Now.AddSeconds(offsetSeconds)));
        if (!ok)
        {
            var e = Assert.Throws<PingaWebhookVerificationException>(() => PingaWebhook.ConstructEvent(Payload, signature, [Secret], now: Now.AddSeconds(offsetSeconds)));
            Assert.Equal(WebhookVerificationFailure.TimestampOutOfTolerance, e.Reason);
        }
    }

    [Fact]
    public void Tolerancia_configuravel()
    {
        var signature = PingaWebhook.Sign(Payload, Secret, Now);
        Assert.True(PingaWebhook.Verify(Payload, signature, Secret, TimeSpan.FromHours(1), Now.AddMinutes(30)));
    }

    [Theory]
    [InlineData(null, WebhookVerificationFailure.MissingSignature)]
    [InlineData("", WebhookVerificationFailure.MissingSignature)]
    [InlineData("v1=abc", WebhookVerificationFailure.MalformedSignature)]
    [InlineData("t=abc,v1=0000000000000000000000000000000000000000000000000000000000000000", WebhookVerificationFailure.MalformedSignature)]
    [InlineData("t=1733400000", WebhookVerificationFailure.MalformedSignature)]
    [InlineData("t=1733400000,v1=xyz", WebhookVerificationFailure.MalformedSignature)]
    public void Header_ausente_ou_malformado(string? header, WebhookVerificationFailure reason)
    {
        var e = Assert.Throws<PingaWebhookVerificationException>(() => PingaWebhook.ConstructEvent(Payload, header, [Secret], now: Now));
        Assert.Equal(reason, e.Reason);
    }

    [Fact]
    public void Sem_segredo_e_erro_de_uso()
    {
        var signature = PingaWebhook.Sign(Payload, Secret, Now);
        Assert.Throws<ArgumentException>(() => PingaWebhook.Verify(Payload, signature, Array.Empty<string>(), now: Now));
    }

    [Fact]
    public async Task Le_o_corpo_bruto_de_um_stream()
    {
        var signature = PingaWebhook.Sign(Payload, Secret, Now);
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(Payload));
        var evt = await PingaWebhook.ConstructEventAsync(stream, signature, [Secret], now: Now);
        Assert.Equal("evt_1", evt.Id);
    }
}
