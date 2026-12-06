using System.Net;
using System.Text;
using Microsoft.CodeAnalysis.CSharp.Scripting;
using Microsoft.CodeAnalysis.Scripting;

namespace Pinga.Tests;

/// <summary>Extrai os blocos C# marcados com &lt;!-- primeiro-envio --&gt; do README e os executa, sem edição.</summary>
[Collection("env")]
public class ReadmeTests
{
    private static string Readme()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "README.md"))) dir = Path.GetDirectoryName(dir);
        return File.ReadAllText(Path.Combine(dir ?? throw new FileNotFoundException("README.md"), "README.md"));
    }

    internal static List<string> QuickstartBlocks(string readme)
    {
        var blocks = new List<string>();
        var lines = readme.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            if (lines[i].Trim() != "<!-- primeiro-envio -->") continue;
            var j = i + 1;
            while (j < lines.Length && !lines[j].StartsWith("```csharp")) j++;
            var sb = new StringBuilder();
            for (j++; j < lines.Length && !lines[j].StartsWith("```"); j++) sb.AppendLine(lines[j]);
            blocks.Add(sb.ToString());
        }
        return blocks;
    }

    private static async Task<string> RunAsync(IReadOnlyList<string> blocks, string? apiKey)
    {
        using var listener = new HttpListener();
        var port = Random.Shared.Next(20000, 40000);
        listener.Prefixes.Add($"http://127.0.0.1:{port}/");
        listener.Start();
        var serving = Task.Run(async () =>
        {
            while (listener.IsListening)
            {
                HttpListenerContext ctx;
                try { ctx = await listener.GetContextAsync(); } catch { return; }
                var body = Encoding.UTF8.GetBytes("""{"delivery_id":"del_1","status":"queued"}""");
                ctx.Response.StatusCode = 202;
                ctx.Response.ContentType = "application/json";
                await ctx.Response.OutputStream.WriteAsync(body);
                ctx.Response.Close();
            }
        });

        var oldKey = Environment.GetEnvironmentVariable("PINGA_API_KEY");
        var oldUrl = Environment.GetEnvironmentVariable("PINGA_BASE_URL");
        var oldOut = Console.Out;
        var oldErr = Console.Error;
        var output = new StringWriter();
        try
        {
            Environment.SetEnvironmentVariable("PINGA_API_KEY", apiKey);
            Environment.SetEnvironmentVariable("PINGA_BASE_URL", $"http://127.0.0.1:{port}");
            Console.SetOut(output);
            Console.SetError(output);
            var options = ScriptOptions.Default
                .AddReferences(typeof(PingaClient).Assembly, typeof(Console).Assembly)
                .AddImports("System", "System.Collections.Generic", "System.Threading.Tasks");
            ScriptState<object>? state = null;
            for (var i = 0; i < blocks.Count; i++)
            {
                try
                {
                    state = state is null
                        ? await CSharpScript.RunAsync(blocks[i], options)
                        : await state.ContinueWithAsync(blocks[i], options);
                }
                catch (Exception e)
                {
                    throw new Xunit.Sdk.XunitException($"Bloco {i + 1} do README falhou: {e.Message}\n--- bloco ---\n{blocks[i]}");
                }
            }
        }
        finally
        {
            Console.SetOut(oldOut);
            Console.SetError(oldErr);
            Environment.SetEnvironmentVariable("PINGA_API_KEY", oldKey);
            Environment.SetEnvironmentVariable("PINGA_BASE_URL", oldUrl);
            listener.Stop();
            await serving;
        }
        return output.ToString();
    }

    [Fact]
    public async Task Quickstart_executa_sem_edicao_contra_mock_local()
    {
        var blocks = QuickstartBlocks(Readme());
        Assert.True(blocks.Count >= 2, "README sem os blocos do quickstart");
        var output = await RunAsync(blocks, "pg_test_chavedeexemplo123");
        Assert.Contains("Entrega del_1", output);
    }

    [Fact]
    public async Task Sem_chave_no_ambiente_o_exemplo_explica_o_que_fazer()
    {
        var output = await RunAsync([QuickstartBlocks(Readme())[0]], null);
        Assert.Contains("Defina PINGA_API_KEY", output);
    }

    [Fact]
    public async Task Bloco_quebrado_falha_apontando_o_bloco()
    {
        var blocks = new List<string> { "var x = 1;", "throw new InvalidOperationException(\"quebrado\");" };
        var e = await Assert.ThrowsAsync<Xunit.Sdk.XunitException>(() => RunAsync(blocks, "pg_test_chavedeexemplo123"));
        Assert.Contains("Bloco 2 do README falhou", e.Message);
    }
}
