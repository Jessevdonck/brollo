using Brollo.Indexing.Details;
using Brollo.Indexing.Media;
using Brollo.Indexing.People;
using Brollo.Indexing.Places;

namespace Brollo.Api.Search;

public sealed class FileFilter(MediaIndex index, PersonIndex people, DetailsIndex details, PlaceIndex places)
{
    // Returns null when the request has no filter, so every file is allowed.
    public IReadOnlySet<long>? FindFiles(SearchRequest request)
    {
        var filters = new List<IReadOnlySet<long>>();
        if (request.People.Count > 0)
        {
            filters.Add(people.GetFilesWithAll(request.People));
        }

        filters.AddRange(request.AnyOf.Select(people.GetFilesWithAny));
        if (request.HasDates)
        {
            filters.Add(details.GetFilesBetween(request.From, request.To));
        }

        if (request.Place is { } place)
        {
            filters.Add(places.GetFilesIn(place));
        }

        if (request.Kind is { } kind)
        {
            filters.Add(index.GetFilesOfKind(kind));
        }

        return filters.Count == 0
            ? null
            : filters.Skip(1).Aggregate(filters[0], (files, next) => files.Where(next.Contains).ToHashSet());
    }
}
