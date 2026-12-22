using Brollo.Indexing.Scanning;

namespace Brollo.Api.Indexing;

// Analysis is the name of the extra analysis that is running, or null while files are being made searchable.
public sealed record IndexingStatus(
    bool Running, string? Analysis, int Done, int Total, IndexingResult? LastResult, string? Error)
{
    public static IndexingStatus Idle { get; } = new(false, null, 0, 0, null, null);
}
