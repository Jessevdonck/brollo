using Brollo.Indexing.Media;

namespace Brollo.Indexing.Texts;

public sealed class DescriptionIndex(MediaIndex index) : TextIndex(index, "descriptions");
