using Brollo.Translation;
using Microsoft.Extensions.Options;

namespace Brollo.Api.Search;

// Returns the text itself when there is no translation model, so a search always works.
public sealed partial class OptionalTranslator : ITranslator, IDisposable
{
    private readonly Lazy<Translator?> _translator;
    private readonly ILogger<OptionalTranslator> _logger;

    public OptionalTranslator(IOptions<LibraryOptions> options, ILogger<OptionalTranslator> logger)
    {
        _logger = logger;
        _translator = new(() => Load(options.Value.ResolvedTranslationModelFolder));
    }

    public string Translate(string text) => _translator.Value?.Translate(text) ?? text;

    public void Dispose()
    {
        if (_translator.IsValueCreated)
        {
            _translator.Value?.Dispose();
        }
    }

    private Translator? Load(string folder)
    {
        if (!Translator.CanLoad(folder))
        {
            LogMissingFiles(folder);
            return null;
        }

        Translator? translator = null;
        try
        {
            translator = Translator.Load(folder);

            // Some damage only shows when the model is used.
            translator.Translate("test");
            return translator;
        }
        catch (Exception exception)
        {
            // Damaged files give many kinds of exceptions, and none of them may stop a search.
            translator?.Dispose();
            LogBrokenModel(exception, folder);
            return null;
        }
    }

    [LoggerMessage(LogLevel.Warning, "Searches are not translated, because files are missing at {Path}. See docs/optional-features.md.")]
    private partial void LogMissingFiles(string path);

    [LoggerMessage(LogLevel.Error, "Searches are not translated, because the model at {Path} can't be loaded.")]
    private partial void LogBrokenModel(Exception exception, string path);
}
