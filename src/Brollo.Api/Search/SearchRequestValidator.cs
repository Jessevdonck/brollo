namespace Brollo.Api.Search;

public static class SearchRequestValidator
{
    private const int MaxQueryLength = 500;
    private const int MaxFiles = 200;
    private const int MaxOffset = 1_000_000;
    private const int MaxPeople = 10;

    // Returns null when the request is fine.
    public static (string Field, string Message)? FindProblem(SearchRequest request) => request switch
    {
        { Query.Length: > MaxQueryLength } => ("query", $"Enter {MaxQueryLength} characters at most."),
        { People.Count: > MaxPeople } => ("person", $"Choose {MaxPeople} people at most."),
        _ when request.From > request.To => ("to", "The last day cannot be before the first day."),
        { Kind: { } kind } when !Enum.IsDefined(kind) => ("kind", "Choose Photo or Video."),
        { MaxFiles: < 1 or > MaxFiles } => ("limit", $"Choose a limit between 1 and {MaxFiles}."),
        { Offset: < 0 or > MaxOffset } => ("offset", $"Choose an offset between 0 and {MaxOffset}."),
        _ => null,
    };
}
