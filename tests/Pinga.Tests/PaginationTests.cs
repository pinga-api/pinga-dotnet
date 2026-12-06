using System.Net;

namespace Pinga.Tests;

public class PaginationTests
{
    [Fact]
    public async Task Await_foreach_percorre_as_paginas_pelo_cursor()
    {
        var (pinga, handler, _) = TestClient.Create();
        handler.EnqueueJson("""{"data":[{"id":"a","email":"a@x"},{"id":"b","email":"b@x"}],"has_more":true,"next_cursor":"c2"}""")
            .EnqueueJson("""{"data":[{"id":"c","email":"c@x"}],"has_more":true,"next_cursor":"c3"}""")
            .EnqueueJson("""{"data":[{"id":"d","email":"d@x"}],"has_more":false,"next_cursor":null}""");

        var ids = new List<string>();
        await foreach (var s in pinga.Suppressions.List(new ListSuppressionsParams { Reason = "bounce", Limit = 2 })) ids.Add(s.Id);

        Assert.Equal(["a", "b", "c", "d"], ids);
        Assert.Equal("?reason=bounce&limit=2", handler.Requests[0].Uri.Query);
        Assert.Equal("?reason=bounce&limit=2&cursor=c2", handler.Requests[1].Uri.Query);
        Assert.Equal("?reason=bounce&limit=2&cursor=c3", handler.Requests[2].Uri.Query);
    }

    [Fact]
    public async Task Para_quando_has_more_vem_sem_cursor()
    {
        var (pinga, handler, _) = TestClient.Create();
        handler.EnqueueJson("""{"data":[{"id":"a"}],"has_more":true}""");
        var items = new List<Webhook>();
        await foreach (var w in pinga.Webhooks.List()) items.Add(w);
        Assert.Single(items);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task Cursor_inicial_e_opaco_e_paginas_manuais()
    {
        var (pinga, handler, _) = TestClient.Create();
        handler.EnqueueJson("""{"data":[{"id":"t1"}],"has_more":true,"next_cursor":"eyJ4Ijo/fQ=="}""")
            .EnqueueJson("""{"data":[{"id":"t2"}],"has_more":false}""");

        var list = pinga.Templates.List(new ListTemplatesParams { Cursor = "abc/+=", Limit = 1 });
        var page = await list.GetPageAsync();
        Assert.True(page.HasNextPage);
        var next = await list.GetPageAsync(page.NextCursor);
        Assert.False(next.HasNextPage);

        Assert.Equal("?limit=1&cursor=abc%2F%2B%3D", handler.Requests[0].Uri.Query);
        Assert.Equal("?limit=1&cursor=eyJ4Ijo%2FfQ%3D%3D", handler.Requests[1].Uri.Query);
    }

    [Fact]
    public async Task AsPages_devolve_paginas_inteiras()
    {
        var (pinga, handler, _) = TestClient.Create();
        handler.EnqueueJson("""{"data":[{"id":"1"},{"id":"2"}],"has_more":true,"next_cursor":"n"}""")
            .EnqueueJson("""{"data":[{"id":"3"}],"has_more":false}""");
        var sizes = new List<int>();
        await foreach (var page in pinga.Templates.ListVersions("t1").AsPages()) sizes.Add(page.Data.Count);
        Assert.Equal([2, 1], sizes);
        Assert.All(handler.Requests, r => Assert.Equal("/v1/templates/t1/versions", r.Uri.AbsolutePath));
    }

    [Fact]
    public async Task Erro_no_meio_da_iteracao_sobe()
    {
        var (pinga, handler, _) = TestClient.Create(o => o.MaxRetries = 0);
        handler.EnqueueJson("""{"data":[{"id":"1"}],"has_more":true,"next_cursor":"n"}""")
            .Enqueue(HttpStatusCode.BadRequest, """{"type":"https://pinga.api.br/errors/invalid-cursor"}""");
        var error = await Assert.ThrowsAsync<PingaException>(async () =>
        {
            await foreach (var _ in pinga.Deliveries.List()) { }
        });
        Assert.Equal("https://pinga.api.br/errors/invalid-cursor", error.Type);
    }
}
