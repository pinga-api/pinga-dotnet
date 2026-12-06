// Gate de cobertura SDK × contrato. Ver Coverage.cs.
//
//   dotnet run --project tools/Pinga.CoverageGate                         # contrato vendorizado
//   dotnet run --project tools/Pinga.CoverageGate -- --contract <url|arquivo>
//
// Roda a partir da raiz do repositório (ou passe --root).
using System.Text.Json;
using Pinga;
using Pinga.CoverageGate;

string? contractSource = null;
var root = Directory.GetCurrentDirectory();
for (var i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--contract" when i + 1 < args.Length:
            contractSource = args[++i];
            break;
        case "--root" when i + 1 < args.Length:
            root = args[++i];
            break;
        default:
            Console.Error.WriteLine($"Argumento desconhecido: {args[i]}");
            return 2;
    }
}
contractSource ??= Path.Combine(root, "openapi", "openapi-public.json");

string contractText;
if (Uri.TryCreate(contractSource, UriKind.Absolute, out var uri) && (uri.Scheme == "http" || uri.Scheme == "https"))
{
    using var http = new HttpClient();
    using var response = await http.GetAsync(uri);
    if (!response.IsSuccessStatusCode)
    {
        Console.Error.WriteLine($"{contractSource} respondeu {(int)response.StatusCode}");
        return 1;
    }
    contractText = await response.Content.ReadAsStringAsync();
}
else
{
    contractText = await File.ReadAllTextAsync(contractSource);
}

using var contractDoc = JsonDocument.Parse(contractText);
using var configDoc = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(root, "sdk-coverage.json")));

var contract = Coverage.ReadContract(contractDoc.RootElement);
var config = Coverage.ReadConfig(configDoc.RootElement);
var registry = Operations.All.ToDictionary(kv => kv.Key, kv => new RegistryEntry(kv.Value.Method, kv.Value.Path, kv.Value.Idempotent));
var sources = Directory.EnumerateFiles(Path.Combine(root, "src", "Pinga"), "*.cs", SearchOption.AllDirectories)
    .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
    .Select(File.ReadAllText);
var used = Coverage.FindUsedOperations(sources);

var report = Coverage.Check(contract, registry, used, config);

Console.WriteLine($"Contrato: {contractSource}");
Console.WriteLine($"Escopo ({string.Join(", ", config.ScopeTags)}): {report.InScope} operações, {report.Covered} cobertas, {report.Excluded} excluídas com motivo.");
if (report.OutOfScopeCovered.Count > 0)
{
    Console.WriteLine($"Cobertas fora do escopo: {string.Join(", ", report.OutOfScopeCovered)}");
}
if (report.Failures.Count > 0)
{
    Console.Error.WriteLine($"\nGate de cobertura falhou ({report.Failures.Count}):");
    foreach (var failure in report.Failures) Console.Error.WriteLine($"  - {failure}");
    return 1;
}
Console.WriteLine("Gate de cobertura OK.");
return 0;
