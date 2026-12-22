namespace Brollo.Faces.Tests;

public sealed class ImageTileTests
{
    [Theory]
    [InlineData(192, 108)]
    [InlineData(738, 415)]
    [InlineData(415, 738)]
    public void Every_face_that_fits_in_the_overlap_is_complete_in_a_tile(int width, int height)
    {
        const int size = 192;
        const int faceSize = 38;
        var tiles = ImageTile.Cover(width, height, size).ToArray();

        for (var x = 0; x + faceSize <= width; x += 7)
        {
            for (var y = 0; y + faceSize <= height; y += 7)
            {
                var face = new DetectedFace(x, y, faceSize, faceSize, 1, []);
                Assert.Contains(tiles, tile => x >= tile.X && y >= tile.Y
                    && x + faceSize <= tile.X + size && y + faceSize <= tile.Y + size
                    && !tile.CutsOff(face, width, height));
            }
        }
    }

    [Fact]
    public void A_face_on_the_edge_of_a_tile_is_cut_off_unless_the_image_ends_there()
    {
        var face = new DetectedFace(170, 0, 22, 22, 1, []);

        Assert.True(new ImageTile(0, 0, 192).CutsOff(face, 400, 192));
        Assert.False(new ImageTile(0, 0, 192).CutsOff(face, 192, 192));
    }
}
