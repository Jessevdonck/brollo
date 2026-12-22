using Brollo.Indexing.Media;

namespace Brollo.Indexing.Texts;

public sealed class SpeechIndex(MediaIndex index) : TextIndex(index, "speech");
