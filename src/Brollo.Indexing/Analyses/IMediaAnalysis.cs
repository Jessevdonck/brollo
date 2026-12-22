using Brollo.Indexing.Media;

namespace Brollo.Indexing.Analyses;

// Finds something extra in files that are already in the index, such as speech.
public interface IMediaAnalysis
{
    string Name { get; }

    // Files are analyzed again after a change of model.
    string Model { get; }

    bool Supports(MediaKind kind);

    void Analyze(long fileId, string path, CancellationToken cancellationToken);

    // Runs after the files, also when some are left for a next run.
    void Complete(CancellationToken cancellationToken);

    // Frees the memory of the model, so the next analysis can use it.
    void Unload();
}
