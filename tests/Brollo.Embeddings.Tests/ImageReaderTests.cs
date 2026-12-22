using ImageMagick;

namespace Brollo.Embeddings.Tests;

public class ImageReaderTests
{
    [Fact]
    public void An_empty_or_damaged_image_is_invalid()
    {
        Assert.Throws<InvalidDataException>(() => ImageReader.Read(new MemoryStream(), image => image.Width));
        Assert.Throws<InvalidDataException>(() => ImageReader.Read(new MemoryStream([1, 2, 3]), image => image.Width));
        Assert.Throws<InvalidDataException>(() => ImageReader.ReadHeader(new MemoryStream(), image => image.Width));
    }

    [Fact]
    public void Too_little_memory_does_not_make_the_image_invalid()
    {
        using var image = new MagickImage(MagickColors.Red, 2, 2);
        using var stream = new MemoryStream(image.ToByteArray(MagickFormat.Png));

        Assert.Throws<IOException>(() => ImageReader.Read<int>(
            stream, _ => throw new MagickResourceLimitErrorException("No memory.")));
    }
}
