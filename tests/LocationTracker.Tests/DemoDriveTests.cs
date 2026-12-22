using LocationTracker.Data;
using LocationTracker.Models;
using LocationTracker.Services;
using SQLite;

namespace LocationTracker.Tests;

public sealed class DemoDriveTests : IAsyncLifetime
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "locationtracker-demo-" + Guid.NewGuid());
    private string DatabasePath => Path.Combine(directory, "history.db3");
    private static readonly DateTime StartUtc = new(2026, 9, 20, 10, 0, 0, DateTimeKind.Utc);
    public Task InitializeAsync() { Directory.CreateDirectory(directory); return Task.CompletedTask; }
    public Task DisposeAsync() { Directory.Delete(directory, true); return Task.CompletedTask; }

    [Fact]
    public void DemoHasValidOrderedLabeledPointsAndCorrectEndpoints()
    {
        var points = DemoDrive.Create(StartUtc);
        Assert.Equal(38, points.Count);
        Assert.All(points, point =>
        {
            Assert.True(point.IsDemo);
            Assert.True(LocationSampleFilter.IsValid(point));
            Assert.Null(point.AccuracyMeters);
        });
        Assert.Equal(38.627075, points[0].Latitude);
        Assert.Equal(-90.199631, points[0].Longitude);
        Assert.Equal(39.010389, points[^1].Latitude);
        Assert.Equal(-84.637538, points[^1].Longitude);
        for (int i = 1; i < points.Count; i++)
            Assert.Equal(TimeSpan.FromMinutes(8), points[i].TimestampUtc - points[i - 1].TimestampUtc);
        Assert.Equal(38, new HeatMapService().BuildCells(points).Sum(cell => cell.Count));
    }

    [Fact]
    public void DemoRequiresExplicitUtcTime()
    {
        Assert.Throws<ArgumentException>(() => DemoDrive.Create(default));
        Assert.Throws<ArgumentException>(() => DemoDrive.Create(DateTime.SpecifyKind(StartUtc, DateTimeKind.Unspecified)));
    }

    [Fact]
    public async Task RepeatedConcurrentImportsDoNotDuplicateOrOverwriteDeviceHistory()
    {
        await using (var database = new LocationDatabase(DatabasePath))
        {
            await database.AddAsync(new LocationRecord
            {
                Latitude = 38.6, Longitude = -90.2, TimestampUtc = StartUtc.AddHours(-1)
            });
            var outcomes = await Task.WhenAll(Enumerable.Range(0, 3)
                .Select(_ => database.AddDemoDriveAsync(DemoDrive.Create(StartUtc))));
            Assert.Single(outcomes, inserted => inserted);
        }
        await using var reopened = new LocationDatabase(DatabasePath);
        var rows = await reopened.GetAllAsync();
        Assert.Equal(39, rows.Count);
        Assert.Equal(38, rows.Count(row => row.IsDemo));
        Assert.Single(rows, row => !row.IsDemo);
    }

    [Fact]
    public async Task InvalidBatchDoesNotPartiallyImport()
    {
        var demo = DemoDrive.Create(StartUtc);
        demo[^1].Latitude = double.NaN;
        await using var database = new LocationDatabase(DatabasePath);
        await Assert.ThrowsAsync<ArgumentException>(() => database.AddDemoDriveAsync(demo));
        Assert.Empty(await database.GetAllAsync());
    }

    [Fact]
    public async Task UnlabeledBatchIsRejectedAndClearAllowsFreshImport()
    {
        await using var database = new LocationDatabase(DatabasePath);
        var demo = DemoDrive.Create(StartUtc);
        demo[0].IsDemo = false;
        await Assert.ThrowsAsync<ArgumentException>(() => database.AddDemoDriveAsync(demo));
        Assert.True(await database.AddDemoDriveAsync(DemoDrive.Create(StartUtc)));
        await database.ClearAsync();
        Assert.Empty(await database.GetAllAsync());
        Assert.True(await database.AddDemoDriveAsync(DemoDrive.Create(StartUtc.AddDays(1))));
    }

    [Fact]
    public async Task ExistingSchemaMigratesWithoutLosingDeviceRecords()
    {
        using (var old = new SQLiteConnection(DatabasePath))
        {
            old.Execute("CREATE TABLE LocationRecords (Id INTEGER PRIMARY KEY AUTOINCREMENT, Latitude REAL, Longitude REAL, TimestampUtc BIGINT, AccuracyMeters REAL)");
            old.Execute("INSERT INTO LocationRecords (Latitude, Longitude, TimestampUtc) VALUES (?, ?, ?)", 38.6, -90.2, StartUtc.Ticks);
        }
        await using var database = new LocationDatabase(DatabasePath);
        var record = Assert.Single(await database.GetAllAsync());
        Assert.False(record.IsDemo);
        Assert.Equal(38.6, record.Latitude);
        Assert.True(await database.AddDemoDriveAsync(DemoDrive.Create(StartUtc)));
        Assert.Equal(39, (await database.GetAllAsync()).Count);
    }
}
