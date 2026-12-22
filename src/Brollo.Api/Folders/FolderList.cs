using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Brollo.Api.Folders;

// Remembers which index belongs to which media folder, so the names of people are still there after switching back.
public sealed class FolderList(string dataFolder)
{
    private static readonly StringComparer PathComparer =
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    private readonly string _path = Path.Combine(dataFolder, "folders.json");

    public bool Exists => File.Exists(_path);

    public static string Normalize(string folder) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));

    public static bool AreSame(string folder, string other) => PathComparer.Equals(Normalize(folder), Normalize(other));

    // The folder that was used last comes first.
    public IReadOnlyList<KnownFolder> GetAll()
    {
        if (!Exists)
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<KnownFolder[]>(File.ReadAllText(_path)) ?? [];
        }
        catch (JsonException exception)
        {
            throw new InvalidOperationException($"The list of folders at {_path} can't be read.", exception);
        }
    }

    public string GetIndexPath(string folder) =>
        GetAll().FirstOrDefault(known => AreSame(known.Path, folder))?.IndexPath
        ?? Path.GetFullPath(Path.Combine(dataFolder, "index", $"{ShortHash(folder)}.db"));

    public void Remember(string folder, string indexPath)
    {
        var used = new KnownFolder(Normalize(folder), Path.GetFullPath(indexPath));

        // An index follows one folder, so another folder that had this index loses it.
        var others = GetAll().Where(known =>
            !AreSame(known.Path, used.Path) && !PathComparer.Equals(known.IndexPath, used.IndexPath));
        Save([used, .. others]);
    }

    public void Save(KnownFolder[] folders)
    {
        var json = JsonSerializer.Serialize(folders, Json);
        Directory.CreateDirectory(dataFolder);
        var temporary = $"{_path}.tmp";
        File.WriteAllText(temporary, json);
        File.Move(temporary, _path, overwrite: true);
    }

    private static string ShortHash(string folder)
    {
        var path = Normalize(folder);
        var key = OperatingSystem.IsWindows() ? path.ToUpperInvariant() : path;
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)))[..16];
    }
}
