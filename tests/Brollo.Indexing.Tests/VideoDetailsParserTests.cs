using Brollo.Indexing.Details;
using Brollo.Indexing.Places;

namespace Brollo.Indexing.Tests;

public class VideoDetailsParserTests
{
    [Fact]
    public void The_time_at_the_place_itself_goes_first()
    {
        var (takenAt, position) = VideoDetailsParser.Parse(new Dictionary<string, string>
        {
            ["creation_time"] = "2024-07-01T22:30:00.000000Z",
            ["com.apple.quicktime.creationdate"] = "2024-07-02T07:30:00+0900",
            ["com.apple.quicktime.location.ISO6709"] = "+35.6586+139.7454+020.000/",
        });

        Assert.Equal(new DateTime(2024, 7, 2, 7, 30, 0), takenAt);
        Assert.Equal(new GeoPosition(35.6586, 139.7454), position);
    }

    [Fact]
    public void Another_camera_gets_the_time_zone_of_this_computer()
    {
        var (takenAt, _) = VideoDetailsParser.Parse(
            new Dictionary<string, string> { ["creation_time"] = "2024-07-01T10:20:30.000000Z" });

        Assert.Equal(new DateTime(2024, 7, 1, 10, 20, 30, DateTimeKind.Utc).ToLocalTime(), takenAt);
    }

    [Theory]
    [InlineData("1904-01-01T00:00:00Z", "+00.0000+000.0000/")]
    [InlineData("1970-01-01T00:00:00Z", "+95.0000+003.0000/")]
    [InlineData("yesterday", "at home")]
    public void Values_that_make_no_sense_are_ignored(string time, string location) =>
        Assert.Equal(
            (null, null),
            VideoDetailsParser.Parse(new Dictionary<string, string> { ["creation_time"] = time, ["location"] = location }));

    [Fact]
    public void Positions_can_be_south_and_west() =>
        Assert.Equal(
            new GeoPosition(-22.9519, -43.2105),
            VideoDetailsParser.Parse(new Dictionary<string, string> { ["location"] = "-22.9519-043.2105/" }).Position);
}
