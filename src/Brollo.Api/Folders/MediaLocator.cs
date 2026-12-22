using Brollo.Indexing.Media;
using Microsoft.Extensions.Options;

namespace Brollo.Api.Folders;

public sealed class MediaLocator(MediaIndex index, IOptions<LibraryOptions> options)
{
    // Only finds indexed files that exist inside the media folder.
    public (MediaFile File, string FullPath)? Find(long fileId)
    {
        if (index.FindFile(fileId) is not { } file)
        {
            return null;
        }

        var root = options.Value.MediaRoot;
        var path = Path.GetFullPath(file.Path, root);
        return path.StartsWith(root, StringComparison.Ordinal) && File.Exists(path) ? (file, path) : null;
    }
}
