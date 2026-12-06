// Lógica do gate de cobertura SDK × contrato, separada da CLI (Program.cs) para poder ser testada.
//
// Mesmo desenho do SDK TypeScript (pinga-node, scripts/coverage.ts):
//   1. o SDK declara, num registro (src/Pinga/Operations.cs), cada operationId que cobre, com método,
//      path e se manda Idempotency-Key;
//   2. o gate lê o contrato publicado (openapi-public.json) e um arquivo de escopo (sdk-coverage.json:
//      tags obrigatórias + exclusões justificadas);
//   3. falha quando uma operação do escopo não tem método, quando um método aponta para uma operação
//      que não existe mais (ou mudou de método, path ou idempotência), quando uma entrada do registro
//      não é usada por nenhum método, e quando uma exclusão está vencida.
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Pinga.CoverageGate;

internal sealed record ContractOperation(string OperationId, string Method, string Path, string? Tag, bool Idempotent);

internal sealed record RegistryEntry(string Method, string Path, bool Idempotent);

internal sealed record Exclusion(string OperationId, string? Reason);

internal sealed record CoverageConfig(IReadOnlyList<string> ScopeTags, IReadOnlyList<Exclusion> Exclusions);

internal sealed record CoverageReport(IReadOnlyList<string> Failures, int InScope, int Covered, int Excluded, IReadOnlyList<string> OutOfScopeCovered);

internal static partial class Coverage
{
    private static readonly string[] Methods = ["get", "post", "put", "patch", "delete"];

    public static Dictionary<string, ContractOperation> ReadContract(JsonElement document)
    {
        var operations = new Dictionary<string, ContractOperation>(StringComparer.Ordinal);
        foreach (var pathItem in document.GetProperty("paths").EnumerateObject())
        {
            foreach (var method in Methods)
            {
                if (!pathItem.Value.TryGetProperty(method, out var operation)) continue;
                if (!operation.TryGetProperty("operationId", out var idElement) || idElement.GetString() is not { Length: > 0 } id) continue;
                string? tag = operation.TryGetProperty("tags", out var tags) && tags.GetArrayLength() > 0 ? tags[0].GetString() : null;
                var idempotent = operation.TryGetProperty("parameters", out var parameters) && parameters.EnumerateArray().Any(p =>
                    p.TryGetProperty("in", out var inElement) && inElement.GetString() == "header" &&
                    p.TryGetProperty("name", out var name) && string.Equals(name.GetString(), "idempotency-key", StringComparison.OrdinalIgnoreCase));
                operations[id] = new ContractOperation(id, method.ToUpperInvariant(), pathItem.Name, tag, idempotent);
            }
        }
        return operations;
    }

    public static CoverageConfig ReadConfig(JsonElement config)
    {
        var tags = config.GetProperty("scope").GetProperty("tags").EnumerateArray().Select(t => t.GetString()!).ToList();
        var exclusions = config.TryGetProperty("exclusions", out var ex)
            ? ex.EnumerateArray().Select(e => new Exclusion(
                e.GetProperty("operationId").GetString()!,
                e.TryGetProperty("reason", out var r) ? r.GetString() : null)).ToList()
            : [];
        return new CoverageConfig(tags, exclusions);
    }

    public static CoverageReport Check(
        IReadOnlyDictionary<string, ContractOperation> contract,
        IReadOnlyDictionary<string, RegistryEntry> registry,
        IReadOnlySet<string> usedByMethods,
        CoverageConfig config)
    {
        var failures = new List<string>();
        var scope = config.ScopeTags.ToHashSet(StringComparer.Ordinal);
        var excluded = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var e in config.Exclusions) excluded[e.OperationId] = e.Reason;

        foreach (var tag in scope)
        {
            if (!contract.Values.Any(op => op.Tag == tag)) failures.Add($"Tag de escopo \"{tag}\" não existe no contrato.");
        }

        foreach (var (operationId, entry) in registry)
        {
            if (!contract.TryGetValue(operationId, out var operation))
            {
                failures.Add($"{operationId}: o SDK tem método para uma operação que não existe mais no contrato.");
                continue;
            }
            if (operation.Method != entry.Method || operation.Path != entry.Path)
            {
                failures.Add($"{operationId}: o SDK chama {entry.Method} {entry.Path}, o contrato diz {operation.Method} {operation.Path}.");
            }
            if (operation.Idempotent != entry.Idempotent)
            {
                failures.Add($"{operationId}: o SDK {(entry.Idempotent ? "manda" : "não manda")} Idempotency-Key, o contrato {(operation.Idempotent ? "declara" : "não declara")} o header.");
            }
            if (!usedByMethods.Contains(operationId))
            {
                failures.Add($"{operationId}: está no registro, mas nenhum método do SDK a chama.");
            }
        }

        foreach (var operationId in usedByMethods.Order(StringComparer.Ordinal))
        {
            if (!registry.ContainsKey(operationId)) failures.Add($"{operationId}: um método chama uma operação que não está no registro.");
        }

        foreach (var (operationId, reason) in excluded)
        {
            if (string.IsNullOrWhiteSpace(reason)) failures.Add($"{operationId}: exclusão sem motivo.");
            if (!contract.TryGetValue(operationId, out var operation))
            {
                failures.Add($"{operationId}: exclusão de uma operação que não existe mais no contrato. Remova a entrada.");
            }
            else if (!scope.Contains(operation.Tag ?? ""))
            {
                failures.Add($"{operationId}: exclusão de uma operação fora do escopo. Remova a entrada.");
            }
            if (registry.ContainsKey(operationId)) failures.Add($"{operationId}: excluída, mas o SDK já a cobre. Remova a exclusão.");
        }

        var inScope = contract.Values.Where(op => op.Tag is not null && scope.Contains(op.Tag)).OrderBy(op => op.OperationId, StringComparer.Ordinal).ToList();
        var covered = 0;
        foreach (var operation in inScope)
        {
            if (registry.ContainsKey(operation.OperationId)) covered++;
            else if (!excluded.ContainsKey(operation.OperationId))
            {
                failures.Add($"{operation.OperationId} ({operation.Method} {operation.Path}, tag \"{operation.Tag}\"): operação do escopo sem método no SDK.");
            }
        }

        var outOfScopeCovered = registry.Keys
            .Where(id => contract.TryGetValue(id, out var op) && op.Tag is not null && !scope.Contains(op.Tag))
            .Order(StringComparer.Ordinal)
            .ToList();

        return new CoverageReport(failures, inScope.Count, covered, excluded.Count, outOfScopeCovered);
    }

    /// <summary>operationIds que os métodos de recurso passam a <c>RequestAsync(...)</c> ou <c>Paginate(...)</c>.</summary>
    public static HashSet<string> FindUsedOperations(IEnumerable<string> sources)
    {
        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (var source in sources)
        {
            foreach (Match match in UsePattern().Matches(source)) used.Add(match.Groups[1].Value);
        }
        return used;
    }

    [GeneratedRegex(@"\b(?:RequestAsync|Paginate)(?:<[^>()]*>)?\(\s*""(\w+)""")]
    private static partial Regex UsePattern();
}
