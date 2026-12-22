namespace Brollo.Places.Tests;

public class PlaceTests
{
    private static readonly Place Liege = new(1, "Li\u00e8ge", "Wallonia", "Belgium", "Leodium,,Luik,L\u00fcttich");

    [Theory]
    [InlineData("liege", true)]
    [InlineData(" Wallonia ", true)]
    [InlineData("belgium", true)]
    [InlineData("Li\u00e8ge, Belgium", true)]
    [InlineData("Li\u00e8ge, Wallonia, Belgium", true)]
    [InlineData("Li\u00e8ge, France", false)]
    [InlineData("Luik", true)]
    [InlineData("luttich, belgium", true)]
    [InlineData("Luik, Wallonia, Belgium", true)]
    [InlineData("Luik, Germany", false)]
    [InlineData("Lui", false)]
    [InlineData("", false)]
    [InlineData("Belg", false)]
    public void A_place_is_found_by_every_level(string text, bool expected) => Assert.Equal(expected, Liege.IsIn(text));

    [Fact]
    public void A_place_without_a_region_has_two_labels()
    {
        var place = new Place(1, "Monaco", null, "Monaco");

        Assert.Equal(["Monaco, Monaco", "Monaco"], place.Labels);
        Assert.False(place.IsIn(""));
    }
}
