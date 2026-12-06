using System.Text.Json;
using Pinga.CoverageGate;

namespace Pinga.Tests;

public class CoverageTests
{
    private static readonly string Root = FindRoot();

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "sdk-coverage.json"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Raiz do repositório não encontrada.");
    }

    private static Dictionary<string, RegistryEntry> Registry() =>
        Operations.All.ToDictionary(kv => kv.Key, kv => new RegistryEntry(kv.Value.Method, kv.Value.Path, kv.Value.Idempotent));

    private static Dictionary<string, ContractOperation> Contract()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "openapi", "openapi-public.json")));
        return Coverage.ReadContract(doc.RootElement);
    }

    private static HashSet<string> Used() => Coverage.FindUsedOperations(
        Directory.EnumerateFiles(Path.Combine(Root, "src", "Pinga"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .Select(File.ReadAllText));

    private static readonly CoverageConfig Scope = new(["Envio", "Tipos de notificação", "Templates", "Entregas", "Webhooks", "Supressões"], []);

    [Fact]
    public void O_sdk_cobre_o_escopo_do_contrato_vendorizado()
    {
        var report = Coverage.Check(Contract(), Registry(), Used(), Scope);
        Assert.Empty(report.Failures);
        Assert.Equal(42, report.InScope);
        Assert.Equal(42, report.Covered);
    }

    [Fact]
    public void Operacao_do_escopo_sem_metodo_falha()
    {
        var contract = Contract();
        contract["novaOperacao"] = new ContractOperation("novaOperacao", "POST", "/v1/emails/batch", "Envio", true);
        var report = Coverage.Check(contract, Registry(), Used(), Scope);
        Assert.Contains(report.Failures, f => f.StartsWith("novaOperacao (POST /v1/emails/batch"));
    }

    [Fact]
    public void Operacao_removida_ou_alterada_no_contrato_falha()
    {
        var contract = Contract();
        contract.Remove("deleteSuppression");
        contract["getDelivery"] = contract["getDelivery"] with { Path = "/v2/deliveries/{id}" };
        contract["sendEmail"] = contract["sendEmail"] with { Idempotent = false };
        var failures = Coverage.Check(contract, Registry(), Used(), Scope).Failures;
        Assert.Contains(failures, f => f.StartsWith("deleteSuppression: o SDK tem método para uma operação que não existe mais"));
        Assert.Contains(failures, f => f.StartsWith("getDelivery: o SDK chama GET /v1/deliveries/{id}, o contrato diz GET /v2/deliveries/{id}"));
        Assert.Contains(failures, f => f.StartsWith("sendEmail: o SDK manda Idempotency-Key, o contrato não declara"));
    }

    [Fact]
    public void Entrega_do_registro_sem_uso_e_uso_fora_do_registro_falham()
    {
        var used = Used();
        used.Remove("getWebhook");
        used.Add("inventada");
        var failures = Coverage.Check(Contract(), Registry(), used, Scope).Failures;
        Assert.Contains("getWebhook: está no registro, mas nenhum método do SDK a chama.", failures);
        Assert.Contains("inventada: um método chama uma operação que não está no registro.", failures);
    }

    [Fact]
    public void Exclusoes_vencidas_ou_sem_motivo_falham()
    {
        var registry = Registry();
        registry.Remove("testWebhook");
        var used = Used();
        used.Remove("testWebhook");
        var config = Scope with
        {
            Exclusions =
            [
                new Exclusion("testWebhook", "precisa de endpoint público"),
                new Exclusion("sendEmail", "motivo"),
                new Exclusion("naoExiste", ""),
            ],
        };
        var report = Coverage.Check(Contract(), registry, used, config);
        Assert.Equal(41, report.Covered);
        Assert.DoesNotContain(report.Failures, f => f.StartsWith("testWebhook"));
        Assert.Contains("sendEmail: excluída, mas o SDK já a cobre. Remova a exclusão.", report.Failures);
        Assert.Contains("naoExiste: exclusão sem motivo.", report.Failures);
        Assert.Contains(report.Failures, f => f.StartsWith("naoExiste: exclusão de uma operação que não existe mais"));
    }

    [Fact]
    public void Tag_de_escopo_inexistente_falha()
    {
        var report = Coverage.Check(Contract(), Registry(), Used(), Scope with { ScopeTags = [.. Scope.ScopeTags, "Inexistente"] });
        Assert.Contains("Tag de escopo \"Inexistente\" não existe no contrato.", report.Failures);
    }

    [Fact]
    public void O_escopo_do_teste_e_o_do_sdk_coverage_json()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "sdk-coverage.json")));
        Assert.Equal(Scope.ScopeTags, Coverage.ReadConfig(doc.RootElement).ScopeTags);
    }

    [Fact]
    public void Versao_do_cliente_bate_com_o_csproj()
    {
        var csproj = File.ReadAllText(Path.Combine(Root, "src", "Pinga", "Pinga.csproj"));
        Assert.Contains($"<Version>{PingaClient.Version}</Version>", csproj);
        Assert.Equal(PingaClient.Version, typeof(PingaClient).Assembly.GetName().Version!.ToString(3));
    }
}
