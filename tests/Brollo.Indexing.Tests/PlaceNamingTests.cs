using Brollo.Indexing.Details;
using Brollo.Indexing.Media;
using Brollo.Indexing.Places;
using Brollo.Places;

namespace Brollo.Indexing.Tests;

public sealed class PlaceNamingTests : IDisposable, IPlaceFinder
{
    private static readonly GeoPosition Ghent = new(51.05, 3.72);
    private static readonly GeoPosition Vienna = new(48.2, 16.37);
    private static readonly GeoPosition Sea = new(0, -30);

    private readonly string _root = Directory.CreateTempSubdirectory("brollo-").FullName;
    private readonly MediaIndex _index;
    private readonly DetailsIndex _details;
    private readonly PlaceIndex _places;
    private int _loadCount;
    private Place? _ghent = new(1, "Gent", "Flanders", "Belgium", "Gand,Ghent");

    public PlaceNamingTests()
    {
        _index = new MediaIndex(Path.Combine(_root, "index.db"), "test-model");
        _details = new DetailsIndex(_index);
        _places = new PlaceIndex(_index);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Files_are_found_by_city_region_and_country()
    {
        var ghent = Add("a.jpg", "2024-07-01 10:00", Ghent);
        var vienna = Add("b.jpg", "2024-07-02 10:00", Vienna);
        var sea = Add("c.jpg", "2024-07-03 10:00", Sea);

        Update();

        Assert.Equal([ghent], _places.GetFilesIn("Flanders"));
        Assert.Equal([ghent], _places.GetFilesIn("Ghent"));
        Assert.Equal([vienna], _places.GetFilesIn("Vienna, Austria"));
        Assert.Null(_places.Find(sea));
        Assert.Contains(new PlaceCount("Belgium", 1), _places.GetPlaces());
        Assert.Contains(new PlaceCount("Gent, Flanders, Belgium", 1), _places.GetPlaces());
    }

    [Fact]
    public void A_file_without_a_position_gets_the_closest_place_of_that_day()
    {
        Add("a.jpg", "2024-07-01 09:00", Ghent);
        Add("b.jpg", "2024-07-01 18:00", Vienna);
        var morning = Add("c.jpg", "2024-07-01 13:00", null);
        var evening = Add("d.jpg", "2024-07-01 23:00", null);
        var nextDay = Add("e.jpg", "2024-07-02 00:10", null);
        var atSea = Add("f.jpg", "2024-07-01 10:00", Sea);
        var copied = Add("g.jpg", "2024-07-01 10:00", null, hasOwnDate: false);

        Update();

        Assert.Equal(("Gent", true), CityOf(morning));
        Assert.Equal(("Vienna", true), CityOf(evening));
        Assert.All([nextDay, atSea, copied], id => Assert.Null(_places.Find(id)));
    }

    [Fact]
    public void Estimated_places_follow_new_files_but_known_places_stay()
    {
        var known = Add("a.jpg", "2024-07-01 09:00", Ghent);
        var estimated = Add("b.jpg", "2024-07-01 13:00", null);
        Update();
        Assert.Equal(("Gent", true), CityOf(estimated));

        Update();
        Assert.Equal(1, _loadCount);
        Add("c.jpg", "2024-07-01 13:05", Vienna);
        Update();

        Assert.Equal(("Vienna", true), CityOf(estimated));
        Assert.Equal(("Gent", false), CityOf(known));
    }

    [Fact]
    public void Another_version_names_all_positions_again()
    {
        var known = Add("a.jpg", "2024-07-01 09:00", Ghent);
        var estimated = Add("b.jpg", "2024-07-01 13:00", null);
        var vienna = Add("c.jpg", "2024-07-02 13:00", Vienna);
        Update();

        _ghent = new Place(3, "Ledeberg", "Flanders", "Belgium");
        Update();
        Assert.Equal(("Gent", false), CityOf(known));
        Update("2");
        Assert.Equal(("Ledeberg", false), CityOf(known));
        Assert.Equal(("Ledeberg", true), CityOf(estimated));

        _ghent = null;
        Update("3");
        Assert.Null(_places.Find(known));
        Assert.Null(_places.Find(estimated));
        Assert.Equal(("Vienna", false), CityOf(vienna));
        Update("3");
        Assert.Equal(4, _loadCount);
    }

    [Fact]
    public void An_estimate_disappears_with_its_source()
    {
        Add("a.jpg", "2024-07-01 09:00", Ghent);
        var estimated = Add("b.jpg", "2024-07-01 13:00", null);
        Update();

        _index.Remove(["a.jpg"]);
        Update();

        Assert.Null(_places.Find(estimated));
        Assert.Empty(_places.GetPlaces());
    }

    [Fact]
    public void A_file_that_changes_loses_its_old_place()
    {
        var id = Add("a.jpg", "2024-07-01 09:00", Ghent);
        Update();

        _details.Save(id, new MediaDetails(new DateTime(2024, 7, 1), Vienna));
        Assert.Null(_places.Find(id));
        Update();

        Assert.Equal(("Vienna", false), CityOf(id));
    }

    public Place? FindNearest(double latitude, double longitude) => latitude switch
    {
        51.05 => _ghent,
        48.2 => new Place(2, "Vienna", null, "Austria"),
        _ => null,
    };

    private (string City, bool IsEstimated) CityOf(long id) =>
        _places.Find(id) is var (place, isEstimated) ? (place.City, isEstimated) : default;

    private long Add(string name, string takenAt, GeoPosition? position, bool hasOwnDate = true)
    {
        _index.Save([(new MediaFile(name, MediaKind.Photo, 1, 1), [new FrameEmbedding(null, [1f, 0f])])]);
        var id = _index.GetFrames().Single(frame => frame.Path == name).FileId;
        _details.Save(id, new MediaDetails(DateTime.Parse(takenAt), position, hasOwnDate));
        return id;
    }

    private void Update(string version = "1") => new PlaceNaming(_index, version, () =>
    {
        _loadCount++;
        return this;
    }).Update(TestContext.Current.CancellationToken);
}
