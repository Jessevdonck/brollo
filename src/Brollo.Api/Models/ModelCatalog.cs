using System.Text.Json;

namespace Brollo.Api.Models;

public sealed class ModelCatalog(IReadOnlyList<ModelPart> parts, LibraryOptions options)
{
    public IReadOnlyList<ModelPart> Parts => parts;

    public IEnumerable<ModelPart> VisibleParts => parts.Where(part => !part.IsHidden || IsInstalled(part));

    public bool CanSearch => parts.Where(part => part.IsRequired).All(IsInstalled);

    public static ModelCatalog Load(string path, LibraryOptions options) =>
        new(JsonSerializer.Deserialize<ModelPart[]>(File.ReadAllText(path), JsonSerializerOptions.Web)!, options);

    public bool IsInstalled(ModelPart part) => part.Files.All(file => File.Exists(GetPath(part, file)));

    public string GetPath(ModelPart part, ModelFile file) =>
        part.Id == "speech" ? options.ResolvedSpeechModelPath : Path.Combine(GetFolder(part), file.Name);

    public Uri GetUrl(ModelFile file) => new(new Uri(options.ModelDownloadUrl), file.Url);

    // Unfinished files are kept, so a download can continue. The checksum keeps an older version apart.
    public string GetUnfinishedPath(ModelPart part, ModelFile file) =>
        $"{GetPath(part, file)}.{file.Sha256[..8]}.part";

    public long GetFinishedBytes(ModelPart part) => part.Files.Sum(file => GetFinishedBytes(part, file));

    public long GetFinishedBytes(ModelPart part, ModelFile file)
    {
        if (File.Exists(GetPath(part, file)))
        {
            return file.Size;
        }

        var unfinished = new FileInfo(GetUnfinishedPath(part, file));
        return unfinished.Exists ? Math.Min(unfinished.Length, file.Size) : 0;
    }

    private string GetFolder(ModelPart part) => part.Id switch
    {
        "search" => Path.GetFullPath(options.ModelFolder),
        "places" => options.ResolvedPlacesFolder,
        "dutch" => options.ResolvedTranslationModelFolder,
        "faces" => options.ResolvedFaceModelFolder,
        _ => throw new InvalidOperationException($"Brollo does not know the part '{part.Id}'."),
    };
}
