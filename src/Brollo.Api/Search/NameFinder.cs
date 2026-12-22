using System.Globalization;
using System.Text.RegularExpressions;
using Brollo.Indexing.People;

namespace Brollo.Api.Search;

// The image model does not know the people in the library, so a name in the query becomes a filter on that person.
public sealed partial class NameFinder(PersonIndex people)
{
    private const CompareOptions Comparison = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;

    private static readonly StringComparer NameComparer = StringComparer.Create(CultureInfo.InvariantCulture, Comparison);

    // English and Dutch words that say nothing without the name, such as in "photos of Anna and Bram".
    private static readonly HashSet<string> Fillers = new(StringComparer.OrdinalIgnoreCase)
    {
        "a", "and", "of", "or", "photo", "photos", "picture", "pictures", "s", "the", "video", "videos", "with",
        "de", "een", "en", "film", "filmpje", "filmpjes", "films", "foto", "fotos", "het", "met", "van",
    };

    // Returns null when there is no name in the query.
    public NamedQuery? Find(string query)
    {
        var found = new List<NamedPerson[]>();

        // The longest name goes first, so "Anna Maria" is not found as "Anna".
        foreach (var (text, sameName) in GetSearchNames().OrderByDescending(entry => entry.Text.Length))
        {
            if (Remove(text, query) is { } rest)
            {
                found.Add(sameName);
                query = rest;
            }
        }

        var saysMore = Word().Matches(query).Any(word => !Fillers.Contains(word.Value));
        return found.Count == 0 ? null : new NamedQuery(found, saysMore ? query.Trim() : null);
    }

    // The full names, and the first names with everyone who has it. A full name wins from an equal first name.
    private IEnumerable<(string Text, NamedPerson[] People)> GetSearchNames()
    {
        var all = people.GetNames().Select(entry => new NamedPerson(entry.Id, entry.Name)).ToArray();
        var firstNames = all
            .GroupBy(person => person.Name.Split(' ')[0], NameComparer)
            .Select(group => (group.Key, group.ToArray()));
        return all.Select(person => (person.Name, new[] { person })).Concat(firstNames);
    }

    // Returns the text without the name, or null when the name is not in it.
    private static string? Remove(string name, string text)
    {
        var compare = CultureInfo.InvariantCulture.CompareInfo;
        for (var start = 0; start < text.Length; start++)
        {
            var index = compare.IndexOf(text.AsSpan(start), name, Comparison, out var length);
            if (index < 0 || length == 0)
            {
                return null;
            }

            start += index;
            var end = start + length;
            if ((start == 0 || !char.IsLetterOrDigit(text[start - 1]))
                && (end == text.Length || !char.IsLetterOrDigit(text[end])))
            {
                return $"{text[..start]} {Possessive().Replace(text[end..], "")}";
            }
        }

        return null;
    }

    [GeneratedRegex(@"[\p{L}\p{M}\p{N}]+")]
    private static partial Regex Word();

    [GeneratedRegex(@"^['’]s\b", RegexOptions.IgnoreCase)]
    private static partial Regex Possessive();
}
