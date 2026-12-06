namespace Pinga;

public sealed class CreateSuppressionRequest
{
    public string Email { get; set; } = "";
    /// <summary>Ex.: <c>manual</c>.</summary>
    public string Reason { get; set; } = "manual";
}

public sealed class Suppression : PingaObject
{
    public string Id { get; init; } = "";
    public string Email { get; init; } = "";
    public string Reason { get; init; } = "";
    public string Source { get; init; } = "";
    public DateTimeOffset CreatedAt { get; init; }
}

public sealed class ListSuppressionsParams : ListParams
{
    public string? Reason { get; set; }
    public string? Source { get; set; }
    public string? Search { get; set; }
}
