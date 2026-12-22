namespace Brollo.Api.Models;

// A feature with the files it needs. Brollo can't search without the required ones.
// A hidden part can't be downloaded in the app, but works when its files are there.
public sealed record ModelPart(
    string Id, string Title, string Description, bool IsRequired, bool IsSuggested, IReadOnlyList<ModelFile> Files,
    bool IsHidden = false);
