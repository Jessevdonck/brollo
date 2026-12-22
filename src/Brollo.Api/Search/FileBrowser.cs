using Brollo.Indexing.Media;
using Brollo.Indexing.People;
using Brollo.Search;

namespace Brollo.Api.Search;

public sealed class FileBrowser(MediaIndex index, PersonIndex people)
{
    // Shows the newest files first, from the whole library without a list of files. Videos open where one of the people is in view.
    public IReadOnlyList<SearchResult> Browse(
        IReadOnlySet<long>? fileIds, IReadOnlyList<long> personIds, int maxFiles)
    {
        var appearances = people.GetAppearances(personIds);
        return [.. index.GetNewestFiles(fileIds, maxFiles).Select(entry => new SearchResult(
            entry.Id,
            entry.File.Path,
            entry.File.Kind,
            Score: null,
            MomentSelector.Select(appearances[entry.Id].Select(time => new Moment(time, Score: null)))))];
    }
}
