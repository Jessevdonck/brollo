using Brollo.Embeddings;
using Brollo.Indexing.Texts;
using Brollo.Search;
using Brollo.Translation;

namespace Brollo.Api.Search;

public sealed class SearchLibrary(
    FrameLibrary frames,
    SpeechIndex speech,
    DescriptionIndex descriptions,
    FileBrowser browser,
    FileFilter filter,
    NameFinder names,
    QueryEmbedder embedder,
    ITranslator translator)
{
    private const int MaxTexts = 1000;

    // Every part of a long list comes from the same order, so the parts fit together.
    public IReadOnlyList<SearchResult> Search(SearchRequest request, float minScore) =>
        [.. FindNamed(request with { MaxFiles = request.Offset + request.MaxFiles }, minScore).Skip(request.Offset)];

    private IReadOnlyList<SearchResult> FindNamed(SearchRequest request, float minScore)
    {
        if (request.IsLiteral || request.Query is not { } query || names.Find(query) is not { } named)
        {
            return Find(request, minScore);
        }

        var people = named.Names.Select(name => name.Select(person => person.Id).ToArray());
        var onlyPeople = request with { Query = null, AnyOf = [.. people] };
        if (named.Rest is null)
        {
            return AddSpoken(Find(onlyPeople, minScore), query, request);
        }

        // The rest can be in another language, so the files of these people are better than nothing.
        var results = Find(onlyPeople with { Query = named.Rest }, minScore);
        return results.Count > 0 ? results : Find(onlyPeople, minScore);
    }

    // Only a name was asked: videos where someone says it come after the ones with that person.
    private IReadOnlyList<SearchResult> AddSpoken(
        IReadOnlyList<SearchResult> results, string query, SearchRequest request)
    {
        var spoken = speech.Search(query, MaxTexts, filter.FindFiles(request));
        return [.. results
            .Concat(ResultMerger.Merge([], spoken, [], request.MaxFiles))
            .DistinctBy(result => result.FileId)
            .Take(request.MaxFiles)];
    }

    private IReadOnlyList<SearchResult> Find(SearchRequest request, float minScore)
    {
        var allowed = filter.FindFiles(request);
        if (request.Query is not { } query)
        {
            var people = request.People.Union(request.AnyOf.SelectMany(ids => ids)).ToArray();
            return browser.Browse(allowed, people, request.MaxFiles);
        }

        // All matches, because the number of them changes the order after merging.
        var queries = Translate(query);
        var embeddings = queries.Select(embedder.Embed).ToArray();
        var seen = frames.Current.Search(embeddings, int.MaxValue, minScore, allowed);
        var described = queries
            .SelectMany(text => descriptions.Search(text, MaxTexts, allowed))
            .DistinctBy(match => (match.FileId, match.Start));
        return ResultMerger.Merge(
            seen,
            speech.Search(query, MaxTexts, allowed),
            [.. described],
            request.MaxFiles);
    }

    // The image model and the descriptions work best in English, but a translation can be wrong. So both texts count.
    private string[] Translate(string query)
    {
        var translated = translator.Translate(query);
        var isSame = translated.Length == 0
            || string.Equals(translated, query.Trim(), StringComparison.OrdinalIgnoreCase);
        return isSame ? [query] : [query, translated];
    }
}
