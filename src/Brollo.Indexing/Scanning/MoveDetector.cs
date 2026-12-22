using Brollo.Indexing.Media;

namespace Brollo.Indexing.Scanning;

// Recognizes files that got another name or folder, so everything that is known about them stays.
internal static class MoveDetector
{
    public static IReadOnlyList<FileMove> Find(IEnumerable<MediaFile> missing, IEnumerable<MediaFile> added)
    {
        var (from, to) = (missing.ToHashSet(), added.ToHashSet());

        // Files that were copied together can have the same size and time. Then the name can still tell them apart.
        return [.. Match(from, to, GetName), .. Match(from, to, _ => "")];
    }

    // Leaves out files with more than one candidate, because a wrong guess mixes up two files.
    private static List<FileMove> Match(HashSet<MediaFile> from, HashSet<MediaFile> to, Func<MediaFile, string> getName)
    {
        var candidates = to.ToLookup(file => GetKey(file, getName));
        var moves = from.GroupBy(file => GetKey(file, getName))
            .Where(group => group.Count() == 1 && candidates[group.Key].Count() == 1)
            .Select(group => new FileMove(group.Single(), candidates[group.Key].Single()))
            .ToList();
        from.ExceptWith(moves.Select(move => move.From));
        to.ExceptWith(moves.Select(move => move.To));
        return moves;
    }

    private static (MediaKind, long, long, string) GetKey(MediaFile file, Func<MediaFile, string> getName) =>
        (file.Kind, file.Size, file.ModifiedTicks, getName(file));

    private static string GetName(MediaFile file) => file.Path[(file.Path.LastIndexOf('/') + 1)..];
}
