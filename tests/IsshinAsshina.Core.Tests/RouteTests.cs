using IsshinAsshina.Core.Domain;

namespace IsshinAsshina.Core.Tests;

public sealed class RouteTests
{
    [Fact]
    public void Route_AcceptsCoordinatePairsAndCreatesGoogleMapsDirectionsLink()
    {
        var route = new RouteListItem(
            Guid.NewGuid(),
            "Abidjan & alentours",
            "Bouaké",
            360,
            5.3167,
            -4.0333,
            7.6906,
            -5.0391);

        Assert.Contains("https://www.google.com/maps/dir/?api=1", route.GoogleMapsUrl);
        Assert.Contains("origin=5.3167%2C-4.0333", route.GoogleMapsUrl);
        Assert.Contains("destination=7.6906%2C-5.0391", route.GoogleMapsUrl);
        Assert.Contains("travelmode=driving", route.GoogleMapsUrl);
    }

    [Theory]
    [InlineData(91, 0, 0, 0)]
    [InlineData(0, 181, 0, 0)]
    public void Route_RejectsCoordinatesOutsideGpsRanges(
        double originLatitude,
        double originLongitude,
        double destinationLatitude,
        double destinationLongitude)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Route(
            "Abidjan",
            "Bouaké",
            360,
            originLatitude,
            originLongitude,
            destinationLatitude,
            destinationLongitude));
    }

    [Fact]
    public void Route_RejectsIncompleteCoordinatePair()
    {
        Assert.Throws<ArgumentException>(() => new Route(
            "Abidjan",
            "Bouaké",
            360,
            originLatitude: 5.3167));
    }
}
