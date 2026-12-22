using LocationTracker.Models;

namespace LocationTracker.Services;

public sealed class LocationTrackingService
{
    private int generation;
    private bool active;
    public bool IsTracking => active;
    public event EventHandler<LocationRecord>? LocationReceived;
    public event EventHandler<string>? Failed;

    public LocationTrackingService()
    {
        Geolocation.Default.LocationChanged += OnLocationChanged;
        Geolocation.Default.ListeningFailed += OnListeningFailed;
    }

    public async Task<bool> EnsurePermissionAsync()
    {
        var status = await Permissions.CheckStatusAsync<Permissions.LocationWhenInUse>();
        if (status != PermissionStatus.Granted)
            status = await Permissions.RequestAsync<Permissions.LocationWhenInUse>();
        return status == PermissionStatus.Granted;
    }

    public async Task<bool> StartAsync()
    {
        int requestGeneration = ++generation;
        if (!await EnsurePermissionAsync()) throw new PermissionException("Location access was denied.");
        if (requestGeneration != generation) return false;
        bool started = await Geolocation.Default.StartListeningForegroundAsync(
            new GeolocationListeningRequest(GeolocationAccuracy.High, TimeSpan.FromSeconds(5)));
        if (requestGeneration != generation)
        {
            Geolocation.Default.StopListeningForeground();
            return false;
        }
        active = started;
        return started;
    }

    public void Stop()
    {
        ++generation;
        active = false;
        Geolocation.Default.StopListeningForeground();
    }

    public async Task<Location?> GetCurrentAsync(CancellationToken cancellationToken) =>
        await Geolocation.Default.GetLocationAsync(
            new GeolocationRequest(GeolocationAccuracy.High, TimeSpan.FromSeconds(15)),
            cancellationToken);

    private void OnLocationChanged(object? sender, GeolocationLocationChangedEventArgs args)
    {
        int eventGeneration = generation;
        var position = args.Location;
        var record = new LocationRecord
        {
            Latitude = position.Latitude,
            Longitude = position.Longitude,
            TimestampUtc = position.Timestamp.UtcDateTime,
            AccuracyMeters = position.Accuracy
        };
        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (active && eventGeneration == generation) LocationReceived?.Invoke(this, record);
        });
    }

    private void OnListeningFailed(object? sender, GeolocationListeningFailedEventArgs args)
    {
        int eventGeneration = generation;
        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (eventGeneration != generation) return;
            Stop();
            Failed?.Invoke(this, "Location updates stopped. Check device location services and try again.");
        });
    }
}
