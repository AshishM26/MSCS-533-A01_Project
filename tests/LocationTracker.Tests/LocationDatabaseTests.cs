using LocationTracker.Data;
using LocationTracker.Models;

namespace LocationTracker.Tests;

public sealed class LocationDatabaseTests : IAsyncLifetime
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "locationtracker-tests-" + Guid.NewGuid());
    private string DatabasePath => Path.Combine(directory, "locations.db3");
    public Task InitializeAsync() { Directory.CreateDirectory(directory); return Task.CompletedTask; }
    public Task DisposeAsync() { Directory.Delete(directory, true); return Task.CompletedTask; }

    [Fact]
    public async Task NewDatabaseStartsEmpty()
    {
        await using var database = new LocationDatabase(DatabasePath);
        Assert.Empty(await database.GetAllAsync());
    }

    [Fact]
    public async Task RecordsSurviveReopenInTimestampOrderWithUtcAndAccuracy()
    {
        var earlier = Sample(0);
        var later = Sample(20);
        later.AccuracyMeters = 12.5;
        await using (var database = new LocationDatabase(DatabasePath))
        {
            await database.AddAsync(later);
            await database.AddAsync(earlier);
        }
        await using var reopened = new LocationDatabase(DatabasePath);
        var rows = await reopened.GetAllAsync();
        Assert.Equal(2, rows.Count);
        Assert.Equal(earlier.TimestampUtc, rows[0].TimestampUtc);
        Assert.All(rows, row => Assert.Equal(DateTimeKind.Utc, row.TimestampUtc.Kind));
        Assert.Null(rows[0].AccuracyMeters);
        Assert.Equal(12.5, rows[1].AccuracyMeters);
        Assert.NotEqual(rows[0].Id, rows[1].Id);
    }

    [Fact]
    public async Task ClearPersistsAndDatabaseRemainsUsable()
    {
        await using (var database = new LocationDatabase(DatabasePath))
        {
            await database.AddAsync(Sample(0));
            await database.ClearAsync();
        }
        await using var reopened = new LocationDatabase(DatabasePath);
        Assert.Empty(await reopened.GetAllAsync());
        await reopened.AddAsync(Sample(1));
        Assert.Single(await reopened.GetAllAsync());
    }

    [Fact]
    public async Task ConcurrentInitializationAndInsertsDoNotLoseRecords()
    {
        await using var database = new LocationDatabase(DatabasePath);
        await Task.WhenAll(Enumerable.Range(0, 20).Select(i => database.AddAsync(Sample(i))));
        Assert.Equal(20, (await database.GetAllAsync()).Count);
    }

    [Fact]
    public async Task InvalidRecordCannotBePersisted()
    {
        await using var database = new LocationDatabase(DatabasePath);
        var invalid = Sample(0);
        invalid.Latitude = double.NaN;
        await Assert.ThrowsAsync<ArgumentException>(() => database.AddAsync(invalid));
        Assert.Empty(await database.GetAllAsync());
    }

    private static LocationRecord Sample(int seconds) => new()
    {
        Latitude = 37.42,
        Longitude = -122.08,
        TimestampUtc = new DateTime(2026, 9, 20, 12, 0, 0, DateTimeKind.Utc).AddSeconds(seconds)
    };
}
