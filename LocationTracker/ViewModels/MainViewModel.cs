using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using LocationTracker.Data;
using LocationTracker.Models;
using LocationTracker.Services;

namespace LocationTracker.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged
{
    private readonly LocationDatabase database;
    private readonly LocationTrackingService tracker;
    private readonly HeatMapService heatMap;
    private readonly SemaphoreSlim dataGate = new(1, 1);
    private readonly List<LocationRecord> records = [];
    private bool initialized;
    private bool busy;
    private string status = "Ready. Start tracking to record your location.";
    private int session;
    private CancellationTokenSource? centerCancellation;

    public MainViewModel(LocationDatabase database, LocationTrackingService tracker, HeatMapService heatMap)
    {
        this.database = database;
        this.tracker = tracker;
        this.heatMap = heatMap;
        tracker.LocationReceived += OnLocationReceived;
        tracker.Failed += (_, message) => { ++session; Status = message; RefreshState(); };
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public event EventHandler? HistoryChanged;
    public event EventHandler<Location>? CenterRequested;
    public event EventHandler? DemoRequested;
    public bool IsTracking => tracker.IsTracking;
    public bool IsBusy { get => busy; private set { busy = value; RefreshState(); } }
    public bool CanStart => initialized && !busy && !IsTracking;
    public bool CanStop => IsTracking;
    public bool CanCenter => initialized && !busy;
    public bool CanClear => initialized && !busy && records.Count > 0;
    public bool CanLoadDemo => initialized && !busy && !IsTracking;
    public bool HasDemo => records.Any(record => record.IsDemo);
    public string DemoTitle => DemoDrive.Title;
    public string DemoDestination => DemoDrive.Destination;
    public string DemoDisclaimer => DemoDrive.Disclaimer;
    public string DemoAttribution => DemoDrive.Attribution;
    public string DemoSummary => $"{records.Count(record => record.IsDemo)} demo points stored locally · St. Louis → southern Illinois → southern Indiana → Louisville area → Florence";
    public string SourceSummary => $"{records.Count(record => !record.IsDemo)} device points · {records.Count(record => record.IsDemo)} demo points";
    public IReadOnlyList<LocationRecord> DemoRecords => records.Where(record => record.IsDemo).ToArray();
    public int SampleCount => records.Count;
    public string SampleSummary => SampleCount == 1 ? "1 sample" : $"{SampleCount} samples";
    public string TrackingLabel => IsTracking ? "TRACKING · FOREGROUND" : "TRACKING OFF";
    public string Status { get => status; private set { status = value; OnPropertyChanged(); } }
    public string LastSample => records.Count == 0 ? "No locations saved yet" :
        $"{(records[^1].IsDemo ? "Demo time" : "Last device fix")} {records[^1].TimestampUtc.ToLocalTime():HH:mm:ss} · " +
        (records[^1].AccuracyMeters is double accuracy ? $"accuracy ±{accuracy:F0} m" : "accuracy unavailable");
    public IReadOnlyList<HeatCell> HeatCells { get; private set; } = [];
    public LocationRecord? LatestRecord => records.LastOrDefault();

    public async Task InitializeAsync()
    {
        if (initialized || busy) return;
        await RunAsync(async () =>
        {
            records.AddRange(await database.GetAllAsync());
            initialized = true;
            RebuildHeatMap();
            Status = records.Count == 0 ? "Ready. Start tracking to record your location." :
                $"Loaded {records.Count} saved samples. Tracking is off.";
        });
    }

    public async Task StartAsync()
    {
        if (!CanStart) return;
        await RunAsync(async () =>
        {
            ++session;
            bool started = await tracker.StartAsync();
            Status = started ? "Recording while this app is open. Waiting for a location…" :
                "Tracking did not start. Check location services and try again.";
        });
    }

    public async Task LoadDemoDriveAsync()
    {
        if (!CanLoadDemo) return;
        await RunAsync(async () =>
        {
            // Artificial historical times, explicitly identified as demo data in the UI.
            await database.AddDemoDriveAsync(DemoDrive.Create(DateTime.UtcNow.AddHours(-6)));
            records.Clear();
            records.AddRange(await database.GetAllAsync());
            RebuildHeatMap();
            Status = "Demo drive loaded. No GPS capture was performed. Map tiles still need platform setup.";
            DemoRequested?.Invoke(this, EventArgs.Empty);
        });
    }

    public async Task StopAsync(string message = "Tracking stopped. Your history is saved.")
    {
        ++session;
        centerCancellation?.Cancel();
        StopProvider();
        // Drain an in-flight write before announcing that recording has stopped.
        await dataGate.WaitAsync();
        try { Status = message; RefreshState(); }
        finally { dataGate.Release(); }
    }

    public async Task CenterAsync()
    {
        if (!CanCenter) return;
        await RunAsync(async () =>
        {
            centerCancellation = new CancellationTokenSource();
            try
            {
                if (!await tracker.EnsurePermissionAsync()) throw new PermissionException("Location access was denied.");
                var location = await tracker.GetCurrentAsync(centerCancellation.Token);
                if (location is null) Status = "No location fix yet. Check device location settings and try again.";
                else
                {
                    CenterRequested?.Invoke(this, location);
                    Status = IsTracking ? "Map centered. Recording continues." : "Map centered. Tracking is off; no sample was saved.";
                }
            }
            finally { centerCancellation.Dispose(); centerCancellation = null; }
        });
    }

    // The View obtains confirmation before invoking this method.
    public async Task ClearHistoryAsync()
    {
        if (!CanClear) return;
        await StopAsync();
        await RunAsync(async () =>
        {
            await database.ClearAsync();
            records.Clear();
            RebuildHeatMap();
            Status = "History cleared. Tracking is off.";
        });
    }

    private async void OnLocationReceived(object? sender, LocationRecord candidate)
    {
        int receivedSession = session;
        await dataGate.WaitAsync();
        try
        {
            if (!IsTracking || receivedSession != session ||
                !LocationSampleFilter.ShouldAccept(candidate, records.LastOrDefault(row => !row.IsDemo))) return;
            await database.AddAsync(candidate);
            records.Add(candidate);
            RebuildHeatMap();
            Status = "Recording locally. Stop tracking whenever you are done.";
        }
        catch (Exception exception)
        {
            StopProvider();
            ++session;
            ReportError(exception);
        }
        finally { dataGate.Release(); RefreshState(); }
    }

    private async Task RunAsync(Func<Task> action)
    {
        IsBusy = true;
        await dataGate.WaitAsync();
        try { await action(); }
        catch (OperationCanceledException) { Status = "Location request canceled."; }
        catch (Exception exception) { ReportError(exception); }
        finally { dataGate.Release(); IsBusy = false; }
    }

    private void StopProvider()
    {
        try { tracker.Stop(); }
        catch (Exception exception) { Debug.WriteLine(exception.GetType().Name); }
    }

    private void ReportError(Exception exception)
    {
        Debug.WriteLine($"LocationTracker: {exception.GetType().Name}");
        Status = exception switch
        {
            PermissionException => "Location permission denied. Allow location in app settings, then try again.",
            FeatureNotEnabledException => "Device location services are off. Turn them on, then try again.",
            FeatureNotSupportedException => "Location is unavailable on this device.",
            SQLite.SQLiteException => "Local storage could not be accessed. Tracking is off; please restart the app.",
            _ => "The operation could not finish. Please try again."
        };
        if (exception is SQLite.SQLiteException) StopProvider();
    }

    private void RebuildHeatMap()
    {
        HeatCells = heatMap.BuildCells(records);
        RefreshState();
        HistoryChanged?.Invoke(this, EventArgs.Empty);
    }

    private void RefreshState()
    {
        foreach (string name in new[] { nameof(IsBusy), nameof(IsTracking), nameof(CanStart),
            nameof(CanStop), nameof(CanCenter), nameof(CanClear), nameof(SampleCount), nameof(SampleSummary),
            nameof(TrackingLabel), nameof(LastSample), nameof(HeatCells), nameof(CanLoadDemo),
            nameof(HasDemo), nameof(DemoSummary), nameof(SourceSummary), nameof(DemoRecords) })
            OnPropertyChanged(name);
    }

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
