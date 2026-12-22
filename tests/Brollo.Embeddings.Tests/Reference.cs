using System.Runtime.CompilerServices;
using System.Text.Json;

namespace Brollo.Embeddings.Tests;

public sealed record ReferencePhoto(string File, float[] Embedding);

public sealed record ReferenceText(string Text, string? BestMatch, long[] Tokens, float[] Embedding);

public sealed record Reference(ReferencePhoto[] Photos, ReferenceText[] Texts)
{
    private static readonly string Root = Path.GetFullPath(Path.Combine(SourceFolder(), "..", ".."));
    private static readonly string Folder = Path.Combine(Root, "tests", "reference");

    public static Reference Instance { get; } = JsonSerializer.Deserialize<Reference>(
        File.ReadAllText(Path.Combine(Folder, "reference.json")), JsonSerializerOptions.Web)!;

    public static string PhotoPath(string file) => Path.Combine(Folder, "images", file);

    public static string PixelsPath(string file) =>
        Path.Combine(Folder, "pixels", Path.ChangeExtension(file, ".png"));

    public static string ModelPath(string file)
    {
        var path = Path.Combine(Root, "models", "siglip2-base-patch16-224", file);
        Assert.SkipUnless(File.Exists(path), $"{file} is missing. Run generate_reference.py first, see README.md.");
        return path;
    }

    private static string SourceFolder([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
}
