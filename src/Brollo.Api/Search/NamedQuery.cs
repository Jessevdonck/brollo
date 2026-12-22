namespace Brollo.Api.Search;

// The names in a query, and the text without them. A first name can belong to several people, so every name has a list.
// The rest is null when it says nothing more.
public sealed record NamedQuery(IReadOnlyList<IReadOnlyList<NamedPerson>> Names, string? Rest)
{
    public IEnumerable<NamedPerson> People => Names.SelectMany(name => name).Distinct();
}
