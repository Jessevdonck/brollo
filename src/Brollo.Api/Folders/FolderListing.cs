namespace Brollo.Api.Folders;

// Folder and Parent are null for the list of places to start from.
public sealed record FolderListing(string? Folder, string? Parent, IReadOnlyList<string> Subfolders);
