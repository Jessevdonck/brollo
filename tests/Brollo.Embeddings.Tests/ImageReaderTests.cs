using System.Text;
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

    [Theory]
    [InlineData("<svg xmlns='http://www.w3.org/2000/svg' width='9' height='9'/>")]
    [InlineData("<?xml version='1.0'?><svg xmlns='http://www.w3.org/2000/svg' width='9' height='9'/>")]
    [InlineData("  <svg xmlns='http://www.w3.org/2000/svg' width='9' height='9'/>")]
    [InlineData("push graphic-context viewbox 0 0 9 9 pop graphic-context")]
    [InlineData("%PDF-1.4")]
    public void A_drawing_is_not_read_as_a_photo(string content)
    {
        var bytes = Encoding.UTF8.GetBytes(content);

        Assert.Throws<InvalidDataException>(() => ImageReader.Read(new MemoryStream(bytes), image => image.Width));
        Assert.Throws<InvalidDataException>(() => ImageReader.ReadHeader(new MemoryStream(bytes), image => image.Width));
    }

    [Theory]
    [InlineData(MagickFormat.Jpeg)]
    [InlineData(MagickFormat.Png)]
    [InlineData(MagickFormat.WebP)]
    [InlineData(MagickFormat.Avif)]
    [InlineData(MagickFormat.Gif)]
    [InlineData(MagickFormat.Bmp)]
    [InlineData(MagickFormat.Tiff)]
    public void Every_photo_format_can_be_read(MagickFormat format)
    {
        using var image = new MagickImage(MagickColors.Red, 20, 20);
        using var stream = new MemoryStream(image.ToByteArray(format));

        Assert.Equal(20u, ImageReader.Read(stream, photo => photo.Width));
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
