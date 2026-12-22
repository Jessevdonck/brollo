namespace Brollo.Embeddings.Tests;

public class QueryEmbedderTests
{
    [Fact]
    public void Most_of_what_matches_every_text_is_taken_off()
    {
        var embedder = new QueryEmbedder(new FakeEmbedder());

        Assert.Equal([0.5f, -0.125f], embedder.Embed("cat"));
    }

    [Fact]
    public void A_search_works_again_after_a_failure()
    {
        var fake = new FakeEmbedder { Fails = true };
        var embedder = new QueryEmbedder(fake);

        Assert.Throws<InvalidOperationException>(() => embedder.Embed("cat"));
        fake.Fails = false;

        Assert.Equal([0.5f, -0.125f], embedder.Embed("cat"));
    }

    private sealed class FakeEmbedder : IMediaEmbedder
    {
        public bool Fails { get; set; }

        public float[] EmbedText(string text) => text switch
        {
            "cat" => [0.5f, 0.25f],
            _ when Fails => throw new InvalidOperationException("No memory."),
            _ => [0f, 0.5f],
        };

        public float[][] EmbedImages(float[][] images) => throw new NotSupportedException();

        public void UnloadImageModel()
        {
        }
    }
}
