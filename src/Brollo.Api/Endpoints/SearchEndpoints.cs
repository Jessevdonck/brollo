using Brollo.Api.Search;
using Brollo.Indexing.Media;
using Brollo.Search;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;

namespace Brollo.Api.Endpoints;

internal static class SearchEndpoints
{
    public static void MapSearch(this IEndpointRouteBuilder api)
    {
        api.MapGet("/search", Search);
        api.MapGet("/search/people", (string query, NameFinder names) => names.Find(query)?.People ?? []);
    }

    private static Results<Ok<IReadOnlyList<SearchResult>>, ValidationProblem> Search(
        string? query,
        long[]? person,
        DateOnly? from,
        DateOnly? to,
        string? place,
        MediaKind? kind,
        SearchLibrary library,
        MediaIndex index,
        IOptions<LibraryOptions> options,
        bool literal = false,
        int limit = 50,
        int offset = 0)
    {
        var request = new SearchRequest(
            string.IsNullOrWhiteSpace(query) ? null : query,
            person ?? [],
            from,
            to,
            string.IsNullOrWhiteSpace(place) ? null : place,
            limit,
            literal,
            kind,
            offset);
        if (SearchRequestValidator.FindProblem(request) is var (field, message))
        {
            return Validation.Problem(field, message);
        }

        var results = library.Search(request, options.Value.MinScore);
        var versions = index.GetContentVersions(results.Select(result => result.FileId));
        return TypedResults.Ok<IReadOnlyList<SearchResult>>(
            [.. results.Select(result => result with { Version = versions.GetValueOrDefault(result.FileId) })]);
    }
}
