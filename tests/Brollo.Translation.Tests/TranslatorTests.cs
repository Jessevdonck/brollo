using System.Runtime.CompilerServices;
using System.Text.Json;

namespace Brollo.Translation.Tests;

public class TranslatorTests
{
    private static readonly string Root = Path.GetFullPath(Path.Combine(SourceFolder(), "..", ".."));

    [Fact]
    public void Tokens_are_equal_to_Python()
    {
        var folder = GetModelFolder();
        var vocabulary = new Vocabulary(Path.Combine(folder, "source.spm"), Path.Combine(folder, "vocab.json"));
        var texts = JsonSerializer.Deserialize<ReferenceText[]>(
            File.ReadAllText(Path.Combine(Root, "tests", "reference", "translation.json")), JsonSerializerOptions.Web)!;

        Assert.All(texts, text => Assert.Equal(text.Tokens, vocabulary.Encode(text.Text, 64)));
    }

    [Theory]
    [InlineData("bergen", "mountains")]
    [InlineData("een hond", "a dog")]
    [InlineData("wandelen in het bos", "walking in the forest")]
    [InlineData("hiking in the forest", "hiking in the forest")]
    [InlineData("富士山の日の出", "富士山の日の出")]
    public void Only_Dutch_is_translated(string text, string expected)
    {
        using var translator = Translator.Load(GetModelFolder());

        Assert.Equal(expected, translator.Translate(text), ignoreCase: true);
    }

    [Fact]
    public void A_very_long_text_is_cut_off()
    {
        using var translator = Translator.Load(GetModelFolder());

        Assert.NotEmpty(translator.Translate(string.Join(' ', Enumerable.Repeat("een hond in de sneeuw", 100))));
    }

    private static string GetModelFolder()
    {
        var folder = Path.Combine(Root, "models", "translation-nl-en");
        Assert.SkipUnless(Translator.CanLoad(folder), "Run export_translator.py first, see README.md.");
        return folder;
    }

    private static string SourceFolder([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;

    private sealed record ReferenceText(string Text, long[] Tokens);
}
