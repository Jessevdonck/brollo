namespace Brollo.Indexing.Places;

internal static class PlaceEstimator
{
    // Every file without a position gets the place of the file that was made closest in time on the same day.
    public static IEnumerable<(long FileId, long PlaceId)> Estimate(IEnumerable<DatedFile> files)
    {
        foreach (var day in files.GroupBy(file => file.TakenAt.Date))
        {
            var sources = day.Where(file => file.PlaceId is not null).OrderBy(file => file.TakenAt).ToArray();
            if (sources.Length == 0)
            {
                continue;
            }

            var times = Array.ConvertAll(sources, source => source.TakenAt);
            foreach (var file in day.Where(file => !file.HasPosition))
            {
                var next = Array.BinarySearch(times, file.TakenAt);
                next = Math.Min(next < 0 ? ~next : next, sources.Length - 1);
                var previous = Math.Max(next - 1, 0);
                var isPreviousCloser = (file.TakenAt - times[previous]).Duration() < (times[next] - file.TakenAt).Duration();
                yield return (file.Id, sources[isPreviousCloser ? previous : next].PlaceId!.Value);
            }
        }
    }
}
