using LocationTracker.Models;
using LocationTracker.Services;

namespace LocationTracker.Tests;

public sealed class LocationSampleFilterTests
{
    private static readonly DateTime Epoch = new(2026, 9, 20, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void FirstValidSampleIsAccepted() => Assert.True(LocationSampleFilter.ShouldAccept(Sample(), null));

    [Theory]
    [InlineData(double.NaN, 0)]
    [InlineData(0, double.PositiveInfinity)]
    [InlineData(91, 0)]
    [InlineData(0, -181)]
    public void InvalidCoordinatesAreRejected(double latitude, double longitude)
    {
        var sample = Sample();
        sample.Latitude = latitude;
        sample.Longitude = longitude;
        Assert.False(LocationSampleFilter.ShouldAccept(sample, null));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    public void InvalidAccuracyIsRejected(double accuracy)
    {
        var sample = Sample();
        sample.AccuracyMeters = accuracy;
        Assert.False(LocationSampleFilter.IsValid(sample));
    }

    [Fact]
    public void MissingAccuracyIsAllowed() => Assert.True(LocationSampleFilter.IsValid(Sample()));

    [Fact]
    public void NonUtcTimestampIsRejected()
    {
        var sample = Sample();
        sample.TimestampUtc = DateTime.SpecifyKind(Epoch, DateTimeKind.Unspecified);
        Assert.False(LocationSampleFilter.IsValid(sample));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(4)]
    public void StaleOrRapidStationarySamplesAreRejected(int seconds) =>
        Assert.False(LocationSampleFilter.ShouldAccept(Sample(seconds), Sample()));

    [Fact]
    public void StationarySampleAfterFiveSecondsIsAccepted() =>
        Assert.True(LocationSampleFilter.ShouldAccept(Sample(5), Sample()));

    [Fact]
    public void RealMovementIsNotDiscardedByTimeFilter()
    {
        var moving = Sample(1);
        moving.Latitude += 0.001;
        Assert.True(LocationSampleFilter.ShouldAccept(moving, Sample()));
    }

    private static LocationRecord Sample(int seconds = 0) =>
        new() { Latitude = 37.42, Longitude = -122.08, TimestampUtc = Epoch.AddSeconds(seconds) };
}
