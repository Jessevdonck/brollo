namespace Brollo.Search;

public interface IFrameSearch
{
    // Returns the best files first. The number of matching frames in one file must not push out other files.
    // Searches everything when there are no allowed files. With several queries, the best score of a frame counts.
    // Matches that are much weaker than the best one are left out.
    IReadOnlyList<FileMatches> Search(
        IReadOnlyList<float[]> queries, int maxFiles, float minScore, IReadOnlySet<long>? allowedFiles = null);
}
