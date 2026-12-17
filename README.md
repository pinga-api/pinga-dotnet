# Pinga

SDK oficial em .NET da [Pinga](https://pinga.api.br), API de email transacional.

- **.NET 8+**. `HttpClient` via `IHttpClientFactory`, com `AddPinga(...)` para injeção de dependência.
- `System.Text.Json` em snake_case, sem dependência de serialização externa.
- Idempotência, retentativa, paginação (`IAsyncEnumerable<T>`), erros tipados e verificação de
  webhook já resolvidos, com o mesmo comportamento do [SDK TypeScript](https://github.com/pinga-api/pinga-node).

> Versão `0.x`: a superfície pode mudar entre versões menores até o contrato da API estabilizar.

## Instalação

```bash
dotnet add package Pinga
```

## Primeiro envio

Você precisa de uma API key (painel → **Configurações → API keys**), de um domínio remetente
verificado e de um template publicado. O [início rápido](https://docs.pinga.api.br/inicio-rapido)
cobre os três passos.

```bash
export PINGA_API_KEY="<cole-sua-chave-aqui>"   # troque pela chave real (pg_live_... ou pg_test_...)
```

O cliente confere o formato da chave já no construtor e lança `ArgumentException` se ela não for
`pg_live_` ou `pg_test_` seguido de pelo menos 8 caracteres. Os detalhes estão em
[Configuração](#configuração).

<!-- primeiro-envio -->
```csharp
using Pinga;

if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("PINGA_API_KEY")))
{
    Console.Error.WriteLine("Defina PINGA_API_KEY com a sua chave (painel → Configurações → API keys).");
    return;
}

var pinga = new PingaClient(); // lê PINGA_API_KEY do ambiente
var pedidoId = 8412;

var resposta = await pinga.Emails.SendAsync(
    new SendEmailRequest
    {
        Template = TemplateRef.BySlug("resgate_de_brinde"),
        Recipient = new EmailAddress("ana@exemplo.com.br", "Ana"),
        Variables = new Dictionary<string, object?> { ["nome"] = "Ana", ["brinde"] = "camiseta tamanho M" },
        Category = "transactional",
    },
    new SendEmailOptions { IdempotencyKey = $"pedido-{pedidoId}" });

Console.WriteLine($"Entrega {resposta.DeliveryId}: {resposta.Status}");
```

O envio é assíncrono: a resposta (`202`) diz que a Pinga aceitou o trabalho, não que o email chegou.

Envio com HTML direto, sem template (continua no mesmo programa, reaproveita `pinga`):

<!-- primeiro-envio -->
```csharp
await pinga.Emails.SendAsync(new SendEmailRequest
{
    From = new MailAddress("no-reply@suaempresa.com.br", "Sua Empresa"),
    To = new MailAddress("ana@exemplo.com.br"),
    Subject = "Seu recibo",
    Html = "<p>Obrigado pela compra.</p>",
    Category = "transactional",
});
```

## Validar o email no cadastro

`ValidateAsync` aplica ao endereço as mesmas regras do envio, sem gravar nem enviar nada. Use no
formulário de cadastro para pegar erro de digitação antes do primeiro email:

```csharp
var validacao = await pinga.Emails.ValidateAsync("ana@gmial.com");

if (validacao.Result == EmailValidationResult.Undeliverable)
{
    // validacao.Reason: invalid_syntax, likely_typo ou undeliverable_domain
    var dica = validacao.Suggestion is null ? "" : $" Você quis dizer {validacao.Suggestion}?";
    return Results.ValidationProblem(new Dictionary<string, string[]> { ["email"] = [$"Este email não recebe mensagens.{dica}"] });
}
// deliverable ou unknown: siga com o cadastro
```

Endereço recusável é uma resposta normal (`200`), não exceção: `PingaException` fica para a
requisição malformada (`422`, como email vazio) e para as falhas comuns (`401`, `403`, `429`).
`Result` e `Reason` são strings, então um valor novo da API não quebra o seu código. A validação
não revela se o endereço está na sua lista de supressão.

## Injeção de dependência (ASP.NET Core)

```csharp
builder.Services.AddPinga(o => o.ApiKey = builder.Configuration["Pinga:ApiKey"]);

// em qualquer serviço, controller ou endpoint
app.MapPost("/pedidos/{id}/recibo", async (int id, PingaClient pinga) =>
{
    var r = await pinga.Emails.SendAsync(/* ... */ new SendEmailRequest(), new SendEmailOptions { IdempotencyKey = $"pedido-{id}-recibo" });
    return Results.Accepted(value: r.DeliveryId);
});
```

`AddPinga` registra um `HttpClient` nomeado (`"Pinga"`) em `IHttpClientFactory` e devolve o
`IHttpClientBuilder`, para você acrescentar handlers. Também dá para ligar as opções a uma seção de
configuração: `builder.Services.Configure<PingaOptions>(builder.Configuration.GetSection("Pinga"))`.

Fora de DI, `new PingaClient()` usa um `HttpClient` compartilhado pelo processo. Crie um cliente e
reaproveite.

## Recursos

| Recurso | Métodos |
|---|---|
| `pinga.Emails` | `SendAsync`, `ValidateAsync` |
| `pinga.Notifications` | `CreateAsync`, `List`, `GetAsync`, `UpdateAsync`, `DeleteAsync`, `TriggerAsync` |
| `pinga.Templates` | `CreateAsync`, `List`, `GetAsync`, `GetBySlugAsync`, `UpdateAsync`, `DeleteAsync`, `DeletionPreflightAsync`, `ListVersions`, `PublishAsync`, `DiscardDraftAsync`, `ArchiveAsync`, `UnarchiveAsync`, `PreviewAsync`, `DiffVersionAsync`, `RestoreVersionAsync`, `ExportAsync`, `ExportVersionAsync`, `ImportAsync` |
| `pinga.Deliveries` | `List`, `GetAsync`, `ResendAsync`, `ListWebhookAttempts` |
| `pinga.Webhooks` | `CreateAsync`, `List`, `GetAsync`, `UpdateAsync`, `DeleteAsync`, `RotateSecretAsync`, `TestAsync`, `ListAttempts`, `ReactivateAsync`, `ReplayFailedAsync`, `VerifySignature`, `ConstructEvent` |
| `pinga.Suppressions` | `CreateAsync`, `List`, `DeleteAsync` |

As propriedades são PascalCase em C# e saem no wire em `snake_case`, iguais às da
[referência da API](https://docs.pinga.api.br/referencia/envio/emails/post). Campanhas, listas de
contatos, segmentos e domínios remetentes entram numa versão seguinte.

```csharp
// Dispara um tipo de notificação
await pinga.Notifications.TriggerAsync("resgate_de_brinde", new TriggerNotificationRequest
{
    Recipient = new TriggerRecipient { Email = "ana@exemplo.com.br", Name = "Ana" },
    Variables = new Dictionary<string, object?> { ["nome"] = "Ana", ["brinde"] = "camiseta tamanho M" },
});

// Template: UpdateAsync grava rascunho, PublishAsync promove à próxima versão
await pinga.Templates.UpdateAsync(templateId, new UpdateTemplateRequest { Subject = "Seu brinde chegou, {{ nome }}" });
await pinga.Templates.PublishAsync(templateId, new PublishTemplateRequest { ChangeSummary = "novo assunto" });

// Status de uma entrega
var delivery = await pinga.Deliveries.GetAsync(deliveryId);
```

Toda chamada aceita `CancellationToken` como último argumento.

## Paginação

Toda listagem devolve um `PageEnumerable<T>`, que é um `IAsyncEnumerable<T>`: com `await foreach`,
você percorre todos os itens e o SDK busca as páginas seguintes por `next_cursor`, sob demanda.

```csharp
// Todos os bounces, página a página
await foreach (var delivery in pinga.Deliveries.List(new ListDeliveriesParams { Status = "bounced", Limit = 100 }))
{
    Console.WriteLine(delivery.Id);
}

// Controle manual
var templates = pinga.Templates.List(new ListTemplatesParams { Limit = 20 });
var page = await templates.GetPageAsync();
while (page.HasNextPage)
{
    page = await templates.GetPageAsync(page.NextCursor);
}

// Página a página
await foreach (var p in pinga.Suppressions.List().AsPages()) { /* p.Data */ }
```

O cursor é opaco: guarde e reenvie `NextCursor` como está (`new ListDeliveriesParams { Cursor = ... }`).

## Webhooks

Verifique a assinatura com o **corpo bruto** da requisição, antes de interpretar o JSON.

Minimal API:

```csharp
app.MapPost("/webhooks/pinga", async (HttpRequest request, IConfiguration config) =>
{
    try
    {
        var evt = await PingaWebhook.ConstructEventAsync(
            request.Body,
            request.Headers[PingaWebhook.SignatureHeader],
            [config["Pinga:WebhookSecret"]!]);

        if (evt.Type == "email.bounced")
        {
            // ...
        }
        return Results.NoContent();
    }
    catch (PingaWebhookVerificationException)
    {
        return Results.BadRequest();
    }
});
```

Controller:

```csharp
[Route("webhooks/pinga")]
public class PingaWebhookController(IConfiguration config) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Receive(CancellationToken ct)
    {
        try
        {
            var evt = await PingaWebhook.ConstructEventAsync(
                Request.Body, Request.Headers[PingaWebhook.SignatureHeader], [config["Pinga:WebhookSecret"]!], cancellationToken: ct);
            return NoContent();
        }
        catch (PingaWebhookVerificationException)
        {
            return BadRequest();
        }
    }
}
```

- a comparação é em tempo constante (`CryptographicOperations.FixedTimeEquals`);
- assinatura com mais de 5 minutos de diferença do relógio local é recusada (o parâmetro `tolerance` muda);
- durante a rotação do segredo, passe os dois: `[novo, antigo]`. A rotação vale na entrega
  seguinte, sem janela de graça no servidor;
- `PingaWebhook.Verify(...)` devolve `true`/`false` em vez de lançar, e
  `PingaWebhook.ConstructEvent(...)` aceita o corpo como `string` ou `byte[]`;
- `PingaWebhook.Sign(...)` gera um header válido, para testar o seu endpoint.

## Configuração

```csharp
var pinga = new PingaClient(new PingaOptions
{
    ApiKey = Environment.GetEnvironmentVariable("PINGA_API_KEY"), // padrão: PINGA_API_KEY
    BaseUrl = "https://api.pinga.api.br",   // padrão; ou PINGA_BASE_URL
    MaxRetries = 2,                         // retentativas automáticas por chamada
    Timeout = TimeSpan.FromSeconds(30),     // por tentativa
});
```

O construtor valida a API key e falha na hora, antes de qualquer chamada:

- sem chave (nem em `ApiKey` nem em `PINGA_API_KEY`): `InvalidOperationException`;
- chave fora do formato `pg_live_<segredo>` ou `pg_test_<segredo>`, em que o segredo tem **8
  caracteres ou mais** entre `A-Z`, `a-z`, `0-9`, `_` e `-`, sem espaço nem quebra de linha:
  `ArgumentException`. A expressão exata é `^pg_(live|test)_[A-Za-z0-9_-]{8,}$`.

Em teste unitário, use um valor que passe nessa regra (`pg_test_chaveteste`); `pg_test` sozinho é
recusado. A chave nunca é conferida contra a API no construtor: o formato certo não garante que ela
existe.

Toda chamada aceita um `RequestOptions` (ou a subclasse do método, como `SendEmailOptions`):
`IdempotencyKey`, `MaxRetries`, `Timeout` e `Headers`.

## Idempotência

As operações que a API protege com `Idempotency-Key` (envio, criação de template, publicação e
outras) sempre saem com uma chave:

- passe `IdempotencyKey` para usar a sua. É o recomendado: uma chave derivada do seu domínio
  (`pedido-8412-recibo`) protege também contra o seu próprio processo reenviar;
- sem ela, o SDK gera uma por chamada e **reaproveita a mesma em todas as retentativas**. Uma
  retentativa automática nunca vira um segundo email.

## Retentativas

O SDK retenta sozinho, até `MaxRetries` vezes:

- `429`, respeitando o `Retry-After`;
- `5xx` e falha de rede, com backoff exponencial e jitter;
- `409` de "requisição com esta chave em andamento".

Só operação idempotente é retentada: `GET`, ou escrita que leva `Idempotency-Key`. Uma escrita sem
chave falha na primeira tentativa, e a decisão de repetir fica com você.

## Erros

Toda falha de chamada é uma `PingaException`. A API responde erros em
[Problem Details](https://docs.pinga.api.br/convencoes), e o SDK expõe os campos:

```csharp
try
{
    await pinga.Emails.SendAsync(new SendEmailRequest
    {
        Template = TemplateRef.BySlug("boas_vindas"),
        Recipient = new EmailAddress("ana@exemplo.com.br"),
    });
}
catch (PingaException e) when (e.Type == "https://pinga.api.br/errors/validation")
{
    // e.Type: URI estável — use este para lógica
    // e.Status: 422
    // e.Title, e.Detail: texto para humanos
    // e.TraceId: mande junto ao pedir suporte
    // e.Errors: validação, campo → mensagens (JsonElement)
    // e.VariableErrors: variáveis de template ausentes ou inválidas
}
```

Erros que nascem no SDK, sem resposta da API, têm `Status` `0` e `Type` em `SdkErrorType`:
`connection_error`, `timeout` (a tentativa passou do `Timeout` configurado) e `invalid_response`.

### Cancelamento

Cancelar o `CancellationToken` que você passou lança **`OperationCanceledException`** (com o seu
token em `CancellationToken`), não `PingaException`, como em qualquer API do .NET. Assim o
desligamento de um `BackgroundService` ou de uma fila não é confundido com falha de envio:

```csharp
try
{
    await pinga.Emails.SendAsync(request, cancellationToken: stoppingToken);
}
catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
{
    // desligando: não é erro, a mensagem volta para a fila
}
catch (PingaException e)
{
    // falha da chamada: API, rede ou timeout do SDK
}
```

O timeout do próprio SDK (`PingaOptions.Timeout` ou `RequestOptions.Timeout`) continua sendo
`PingaException` com `Type == SdkErrorType.Timeout`, porque nesse caso ninguém cancelou nada. Até a
0.2.x o cancelamento também virava `PingaException` (`Type == "aborted"`); a constante
`SdkErrorType.Aborted` continua existindo, mas não é mais emitida.

A API key nunca aparece em mensagem de erro nem em `ToString()` das opções e do cliente.

## Compatibilidade

A API pode acrescentar campos a qualquer momento. Campo desconhecido é ignorado, nunca erro: os
modelos de resposta guardam o que ainda não declaram em `AdditionalProperties`.

## Segurança

Veja a [postura pós-quântica da Pinga](https://docs.pinga.api.br/seguranca-pos-quantica).

## Desenvolvimento

```bash
dotnet test tests/Pinga.Tests                       # testes unitários
dotnet run --project tools/Pinga.CoverageGate       # gate de cobertura SDK × contrato
dotnet test tests/Pinga.SmokeTests                  # smoke de integração (ver SmokeTests.cs)
scripts/verify-package.sh                           # empacota, instala num projeto novo e compila o primeiro envio do README
scripts/sync-contract.sh                            # atualiza openapi/openapi-public.json
```

O smoke é parametrizado por base URL e é pulado sem `PINGA_SMOKE_BASE_URL`. Contra a stack de E2E
local do monorepo:

```bash
PINGA_SMOKE_BASE_URL=http://localhost:8080 PINGA_SMOKE_PROVISION=1 dotnet test tests/Pinga.SmokeTests
```

### Gate de cobertura SDK × contrato

`dotnet run --project tools/Pinga.CoverageGate` compara o registro de operações do SDK
(`src/Pinga/Operations.cs`) com o `openapi-public.json`. Falha quando:

- uma operação das tags em `sdk-coverage.json` não tem método no SDK;
- um método aponta para uma operação que não existe mais, ou que mudou de método, path ou
  exigência de `Idempotency-Key`;
- uma entrada do registro não é chamada por nenhum método;
- uma exclusão está vencida ou sem motivo.

Para deixar uma operação do escopo de fora, acrescente `{ "operationId": "...", "reason": "..." }`
em `exclusions`. O workflow `contract-drift` roda o mesmo gate, todo dia útil, contra o contrato
publicado em `https://docs.pinga.api.br/openapi-public.json`.

### Publicação

O workflow `release` publica no NuGet ([nuget.org/packages/Pinga](https://www.nuget.org/packages/Pinga))
quando um release `v<versão>` é publicado no GitHub, no environment `nuget` (com aprovação), por
Trusted Publishing (OIDC), sem chave de API de longa duração no repositório. A tag precisa bater com
o `<Version>` do `Pinga.csproj`.

## Licença

MIT
