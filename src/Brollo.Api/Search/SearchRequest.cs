using Brollo.Indexing.Media;

namespace Brollo.Api.Search;

// Files must have all the chosen people and be made in the chosen place and period, first and last day included.
// Without a query, the newest files come first. A literal query can contain a name without meaning that person.
public sealed record SearchRequest(
    string? Query,
    IReadOnlyList<long> People,
    DateOnly? From,
    DateOnly? To,
    string? Place,
    int MaxFiles,
    bool IsLiteral = false,
    MediaKind? Kind = null,
    int Offset = 0)
{
    // Files must have at least one person of every list.
    public IReadOnlyList<IReadOnlyList<long>> AnyOf { get; init; } = [];

    public bool HasDates => From is not null || To is not null;
}
