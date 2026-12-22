namespace Brollo.Search;

public static class MomentSelector
{
    private const int MaxMoments = 5;

    private static readonly TimeSpan MinimumGap = TimeSpan.FromSeconds(5);

    // Expects the best moment first and leaves out moments close to a better one.
    public static IReadOnlyList<Moment> Select(IEnumerable<Moment> moments)
    {
        var selected = new List<Moment>();
        foreach (var moment in moments)
        {
            if (selected.Count == MaxMoments)
            {
                break;
            }

            var closest = selected.FindIndex(other => (other.Timestamp - moment.Timestamp).Duration() < MinimumGap);
            if (closest < 0)
            {
                selected.Add(moment);
            }
            else if (selected[closest].Text is null)
            {
                selected[closest] = selected[closest] with { Text = moment.Text };
            }
        }

        return selected;
    }
}
