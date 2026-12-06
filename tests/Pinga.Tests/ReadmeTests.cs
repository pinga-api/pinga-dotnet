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

    /// <summary>Um bloco do README: <c>FirstLine</c> é a linha (1-based, absoluta em README.md) da primeira linha de código.</summary>
    internal sealed record Block(int FirstLine, string Code);

    internal static List<Block> QuickstartBlocks(string readme)
    {
        var blocks = new List<Block>();
        var lines = readme.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            if (lines[i].Trim() != "<!-- primeiro-envio -->") continue;
            var j = i + 1;
            while (j < lines.Length && !lines[j].StartsWith("```csharp")) j++;
            var sb = new StringBuilder();
            var first = j + 2; // j é o índice (0-based) da cerca; o código começa na linha seguinte (1-based = j+2)
            for (j++; j < lines.Length && !lines[j].StartsWith("```"); j++) sb.AppendLine(lines[j]);
            blocks.Add(new Block(first, sb.ToString()));
        }
        return blocks;
    }

    private static async Task<string> RunAsync(IReadOnlyList<Block> blocks, string? apiKey, List<string>? requests = null)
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
                var sent = await new StreamReader(ctx.Request.InputStream, Encoding.UTF8).ReadToEndAsync();
                requests?.Add($"{ctx.Request.HttpMethod} {ctx.Request.Url!.AbsolutePath} auth={ctx.Request.Headers["Authorization"]} idem={ctx.Request.Headers["Idempotency-Key"]} body={sent}");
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
                        ? await CSharpScript.RunAsync(blocks[i].Code, options)
                        : await state.ContinueWithAsync(blocks[i].Code, options);
                }
                catch (Exception e)
                {
                    // Erro de compilação traz a posição relativa ao bloco; converte para a linha absoluta do README.
                    var line = blocks[i].FirstLine;
                    if (e is CompilationErrorException ce && ce.Diagnostics.Length > 0)
                        line += ce.Diagnostics[0].Location.GetLineSpan().StartLinePosition.Line;
                    throw new Xunit.Sdk.XunitException($"Bloco {i + 1} do README falhou em README.md:{line}: {e.Message}\n--- bloco ---\n{blocks[i].Code}");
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
        var requests = new List<string>();
        var output = await RunAsync(blocks, "pg_test_chavedeexemplo123", requests);
        Assert.Contains("Entrega del_1", output);
        Assert.NotEmpty(requests);
        Assert.All(requests, r =>
        {
            Assert.StartsWith("POST /v1/emails", r);
            Assert.Contains("auth=Bearer pg_test_chavedeexemplo123", r);
            Assert.Contains("body={", r); // corpo JSON não vazio
        });
        // Só o 1º bloco passa IdempotencyKey ("pedido-8412"); o 2º (HTML direto) não passa.
        Assert.Single(requests, r => r.Contains("idem=pedido-8412 "));
        Assert.Contains(requests, r => r.Contains("resgate_de_brinde"));
        Assert.Contains(requests, r => r.Contains("Seu recibo"));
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
        var blocks = new List<Block> { new(10, "var x = 1;"), new(20, "throw new InvalidOperationException(\"quebrado\");") };
        var e = await Assert.ThrowsAsync<Xunit.Sdk.XunitException>(() => RunAsync(blocks, "pg_test_chavedeexemplo123"));
        Assert.Contains("Bloco 2 do README falhou em README.md:20", e.Message);
    }

    [Fact]
    public async Task Erro_de_compilacao_cita_README_md_com_linha_absoluta()
    {
        // README sintético: o bloco começa na linha 6 e o erro está na 3a linha do bloco => README.md:8.
        var readme = "# Titulo\n\ntexto\n<!-- primeiro-envio -->\n```csharp\nvar a = 1;\nvar b = 2;\nvar c = naoExiste;\n```\n";
        var blocks = QuickstartBlocks(readme);
        Assert.Equal(6, blocks[0].FirstLine);
        var e = await Assert.ThrowsAsync<Xunit.Sdk.XunitException>(() => RunAsync(blocks, "pg_test_chavedeexemplo123"));
        Assert.Contains("Bloco 1 do README falhou em README.md:8:", e.Message);
    }
}
