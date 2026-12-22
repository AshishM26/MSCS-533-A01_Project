using LocationTracker.Models;
using LocationTracker.Services;

namespace LocationTracker.Tests;

public sealed class HeatMapTests
{
    private readonly HeatMapService service = new();

    [Fact]
    public void EmptyHistoryHasNoCells() => Assert.Empty(service.BuildCells([]));

    [Fact]
    public void SingleLocationHasMaximumIntensity()
    {
        var cell = Assert.Single(service.BuildCells([Point(37.42, -122.08)]));
        Assert.Equal(1, cell.Count);
        Assert.Equal(1, cell.NormalizedIntensity);
        Assert.Equal(54, cell.RadiusMeters);
    }

    [Fact]
    public void NearbyPointsInTheSameCellGroupTogether()
    {
        var center = Assert.Single(service.BuildCells([Point(37.42, -122.08)]));
        var cell = Assert.Single(service.BuildCells([
            Point(center.CenterLatitude, center.CenterLongitude),
            Point(center.CenterLatitude + 0.000001, center.CenterLongitude + 0.000001)]));
        Assert.Equal(2, cell.Count);
    }

    [Fact]
    public void DistantLocationsStaySeparate() =>
        Assert.Equal(2, service.BuildCells([Point(37.42, -122.08), Point(40.71, -74)]).Count);

    [Fact]
    public void CountsAreNormalizedAgainstTheLargestCell()
    {
        var cells = service.BuildCells([Point(37.42, -122.08), Point(37.42, -122.08),
            Point(37.42, -122.08), Point(40.71, -74)]);
        Assert.All(cells, cell => Assert.InRange(cell.NormalizedIntensity, 0, 1));
        Assert.Equal(1, cells.Single(cell => cell.Count == 3).NormalizedIntensity);
        Assert.Equal(1d / 3, cells.Single(cell => cell.Count == 1).NormalizedIntensity);
        Assert.Equal(4, cells.Sum(cell => cell.Count));
    }

    [Fact]
    public void GridIsIndependentOfInputOrder()
    {
        LocationRecord[] records = [Point(12, 17), Point(-43, 170), Point(12, 17)];
        Assert.Equal(service.BuildCells(records), service.BuildCells(records.Reverse()));
    }

    [Theory]
    [InlineData(90, 180)]
    [InlineData(-90, -180)]
    [InlineData(0, 0)]
    public void BoundariesHaveFiniteValidCenters(double latitude, double longitude)
    {
        var cell = Assert.Single(service.BuildCells([Point(latitude, longitude)]));
        Assert.True(LocationSampleFilter.HasValidCoordinates(cell.CenterLatitude, cell.CenterLongitude));
    }

    [Fact]
    public void EquivalentAntimeridianCoordinatesShareACell() =>
        Assert.Equal(2, Assert.Single(service.BuildCells([Point(0, 180), Point(0, -180)])).Count);

    [Fact]
    public void InvalidCoordinatesAreIgnored() =>
        Assert.Empty(service.BuildCells([Point(double.NaN, 0), Point(91, 0), Point(0, 181)]));

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void InvalidGridSizeIsRejected(double size) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new HeatMapService(size));

    private static LocationRecord Point(double latitude, double longitude) =>
        new() { Latitude = latitude, Longitude = longitude, TimestampUtc = DateTime.UtcNow };
}
