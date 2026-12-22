using Brollo.Api.Search;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Brollo.Api.Tests;

public sealed class OptionalTranslatorTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("brollo-").FullName;

    [Fact]
    public void Without_a_model_the_text_stays_the_same() =>
        Assert.Equal("een hond", Translate(Path.Combine(_folder, "missing")));

    [Theory]
    [InlineData("")]
    [InlineData("{}")]
    [InlineData("{\"<unk>\": 1}")]
    public void With_damaged_files_the_text_stays_the_same(string content)
    {
        foreach (var file in new[] { "source.spm", "vocab.json", "encoder.onnx", "decoder.onnx" })
        {
            File.WriteAllText(Path.Combine(_folder, file), content);
        }

        Assert.Equal("een hond", Translate(_folder));
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static string Translate(string folder)
    {
        var options = Options.Create(new LibraryOptions { TranslationModelFolder = folder });
        using var translator = new OptionalTranslator(options, NullLogger<OptionalTranslator>.Instance);
        return translator.Translate("een hond");
    }
}
