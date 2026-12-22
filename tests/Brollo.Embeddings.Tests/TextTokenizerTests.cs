namespace Brollo.Embeddings.Tests;

public class TextTokenizerTests
{
    [Fact]
    public void Tokens_are_equal_to_Python()
    {
        var tokenizer = new TextTokenizer(Reference.ModelPath("tokenizer.model"));

        Assert.All(Reference.Instance.Texts, text => Assert.Equal(text.Tokens, tokenizer.Encode(text.Text)));
    }
}
