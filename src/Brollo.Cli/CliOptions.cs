using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Brollo.Cli;

internal sealed record CliOptions(string MediaFolder, string ModelFolder, string IndexPath, float MinScore)
{
    private const float DefaultMinScore = 0.035f;

    public static CliOptions Parse(string[] args)
    {
        var root = FindRepositoryRoot();
        var folder = args.Length > 0 ? args[0] : Path.Combine(root, "tests", "reference", "images");
        if (!Directory.Exists(folder))
        {
            throw new ArgumentException($"Folder not found: {folder}");
        }

        var minScore = DefaultMinScore;
        if (args.Length > 1
            && !float.TryParse(args[1].Replace(',', '.'), CultureInfo.InvariantCulture, out minScore))
        {
            throw new ArgumentException($"Not a valid minimum score: {args[1]}");
        }

        folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        return new CliOptions(
            folder,
            Path.Combine(root, "models", "siglip2-base-patch16-224"),
            Path.Combine(root, "index", $"{ShortHash(folder.ToUpperInvariant())}.db"),
            minScore);
    }

    private static string ShortHash(string text) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16];

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Brollo.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? Directory.GetCurrentDirectory();
    }
}
