using LocationTracker.Models;
using LocationTracker.Services;
using SQLite;

namespace LocationTracker.Data;

public sealed class LocationDatabase(string databasePath) : IAsyncDisposable
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private SQLiteAsyncConnection? connection;

    private async Task<SQLiteAsyncConnection> GetConnectionAsync()
    {
        if (connection is not null) return connection;
        var database = new SQLiteAsyncConnection(databasePath,
            SQLiteOpenFlags.ReadWrite | SQLiteOpenFlags.Create | SQLiteOpenFlags.FullMutex,
            storeDateTimeAsTicks: true);
        try
        {
            await database.CreateTableAsync<LocationRecord>();
            // This PRAGMA returns a row, so use the scalar API rather than ExecuteAsync.
            // Deleted history should not linger in free database pages.
            await database.ExecuteScalarAsync<int>("PRAGMA secure_delete = ON");
            connection = database;
        }
        catch
        {
            await database.CloseAsync();
            throw;
        }
        return database;
    }

    public async Task<IReadOnlyList<LocationRecord>> GetAllAsync()
    {
        await gate.WaitAsync();
        try
        {
            var database = await GetConnectionAsync();
            var records = await database.Table<LocationRecord>()
                .OrderBy(record => record.TimestampUtc).ThenBy(record => record.Id).ToListAsync();
            // SQLite ticks have no timezone; this column's contract is explicitly UTC.
            foreach (var record in records)
                record.TimestampUtc = DateTime.SpecifyKind(record.TimestampUtc, DateTimeKind.Utc);
            return records;
        }
        finally { gate.Release(); }
    }

    public async Task AddAsync(LocationRecord record)
    {
        if (!LocationSampleFilter.IsValid(record))
            throw new ArgumentException("A valid UTC location record is required.", nameof(record));
        await gate.WaitAsync();
        try { await (await GetConnectionAsync()).InsertAsync(record); }
        finally { gate.Release(); }
    }

    public async Task ClearAsync()
    {
        await gate.WaitAsync();
        try { await (await GetConnectionAsync()).DeleteAllAsync<LocationRecord>(); }
        finally { gate.Release(); }
    }

    public async Task<bool> AddDemoDriveAsync(IReadOnlyList<LocationRecord> demo)
    {
        if (demo.Count == 0 || demo.Any(row => !row.IsDemo || !LocationSampleFilter.IsValid(row)))
            throw new ArgumentException("Only valid, explicitly labeled demo records are allowed.", nameof(demo));
        await gate.WaitAsync();
        try
        {
            var database = await GetConnectionAsync();
            bool inserted = false;
            // Import is atomic and repeat clicks cannot duplicate the demo or overwrite history.
            await database.RunInTransactionAsync(connection =>
            {
                if (connection.Table<LocationRecord>().Where(row => row.IsDemo).Count() != 0) return;
                connection.InsertAll(demo);
                inserted = true;
            });
            return inserted;
        }
        finally { gate.Release(); }
    }

    public async ValueTask DisposeAsync()
    {
        await gate.WaitAsync();
        try
        {
            if (connection is not null) await connection.CloseAsync();
            connection = null;
        }
        finally { gate.Release(); }
    }
}
