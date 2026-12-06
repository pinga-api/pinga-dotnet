using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace Pinga;

/// <summary>Formato de toda listagem da API: paginação por cursor opaco.</summary>
public sealed class CursorPage<T>
{
    public IReadOnlyList<T> Data { get; init; } = [];
    public bool HasMore { get; init; }
    /// <summary>Cursor opaco da próxima página. Guarde e reenvie como está.</summary>
    public string? NextCursor { get; init; }

    /// <summary>Há próxima página. Exige <c>has_more</c> e um cursor: sem cursor, a iteração para em vez de repetir a página.</summary>
    [JsonIgnore]
    public bool HasNextPage => HasMore && !string.IsNullOrEmpty(NextCursor);
}

/// <summary>
/// Resultado de um <c>List(...)</c>. Com <c>await foreach</c>, percorre todos os itens, buscando as páginas
/// seguintes sob demanda. Com <see cref="GetPageAsync"/>, devolve uma página só.
/// </summary>
/// <example>
/// <code>
/// await foreach (var delivery in pinga.Deliveries.List(new() { Status = "bounced" })) { ... }
/// var page = await pinga.Templates.List(new() { Limit = 20 }).GetPageAsync();
/// </code>
/// </example>
public sealed class PageEnumerable<T> : IAsyncEnumerable<T>
{
    private readonly Func<string?, CancellationToken, Task<CursorPage<T>>> _fetch;
    private readonly string? _firstCursor;

    internal PageEnumerable(Func<string?, CancellationToken, Task<CursorPage<T>>> fetch, string? firstCursor)
    {
        _fetch = fetch;
        _firstCursor = firstCursor;
    }

    /// <summary>Busca uma página: a primeira (ou a do cursor passado em <c>List</c>), ou a do <paramref name="cursor"/> dado.</summary>
    public Task<CursorPage<T>> GetPageAsync(string? cursor = null, CancellationToken cancellationToken = default) =>
        _fetch(cursor ?? _firstCursor, cancellationToken);

    /// <summary>Percorre as páginas, uma a uma.</summary>
    public async IAsyncEnumerable<CursorPage<T>> AsPages([EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var page = await _fetch(_firstCursor, cancellationToken).ConfigureAwait(false);
        for (;;)
        {
            yield return page;
            if (!page.HasNextPage) yield break;
            page = await _fetch(page.NextCursor, cancellationToken).ConfigureAwait(false);
        }
    }

    public async IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default)
    {
        await foreach (var page in AsPages(cancellationToken).ConfigureAwait(false))
        {
            foreach (var item in page.Data) yield return item;
        }
    }
}
