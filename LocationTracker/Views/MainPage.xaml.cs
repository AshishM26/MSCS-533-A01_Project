using LocationTracker.Services;
using LocationTracker.ViewModels;
using Microsoft.Maui.Controls.Maps;
using Microsoft.Maui.Maps;

namespace LocationTracker.Views;

public partial class MainPage : ContentPage
{
    private readonly MainViewModel viewModel;
    private bool hasCentered;

    public MainPage(MainViewModel viewModel)
    {
        InitializeComponent();
        this.viewModel = viewModel;
        BindingContext = viewModel;
        viewModel.HistoryChanged += (_, _) => RenderHeatMap();
        viewModel.CenterRequested += (_, location) => CenterMap(location);
        viewModel.DemoRequested += (_, _) => ShowDemoDrive();
#if ANDROID
        var app = Android.App.Application.Context;
        var info = app.PackageManager?.GetApplicationInfo(app.PackageName!,
            Android.Content.PM.PackageInfoFlags.MetaData);
        var key = info?.MetaData?.GetString("com.google.android.geo.API_KEY");
        if (string.IsNullOrWhiteSpace(key) || key == "YOUR_GOOGLE_MAPS_API_KEY")
            MapNotice.Text = "Map setup needed: add your Google Maps key to LocalConfig.props. Tracking and local history still work.";
#else
        MapNotice.Text = "Map tiles require a network connection.";
#endif
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await viewModel.InitializeAsync();
    }

    private async void OnStartClicked(object? sender, EventArgs e)
    {
        await viewModel.StartAsync();
        HistoryMap.IsShowingUser = await Permissions.CheckStatusAsync<Permissions.LocationWhenInUse>()
            == PermissionStatus.Granted;
    }

    private async void OnStopClicked(object? sender, EventArgs e) => await viewModel.StopAsync();
    private async void OnDemoClicked(object? sender, EventArgs e)
    {
        if (!viewModel.HasDemo && !await DisplayAlertAsync("Load simulated drive?",
            "Add 38 labeled demo points from St. Louis to UC Florence. These are not your travel history. Existing records will be kept.",
            "Load demo", "Cancel")) return;
        await viewModel.LoadDemoDriveAsync();
    }
    private async void OnCenterClicked(object? sender, EventArgs e) => await viewModel.CenterAsync();

    private async void OnClearClicked(object? sender, EventArgs e)
    {
        bool confirmed = await DisplayAlertAsync("Clear location history?",
            "All saved samples will be deleted from this app and tracking will stop. This cannot be undone.",
            "Clear history", "Cancel");
        if (confirmed) await viewModel.ClearHistoryAsync();
    }

    private void RenderHeatMap()
    {
        HistoryMap.MapElements.Clear();
        if (viewModel.HasDemo)
        {
            var route = new Polyline { StrokeColor = Color.FromArgb("#355C91"), StrokeWidth = 4 };
            foreach (var record in viewModel.DemoRecords)
                route.Geopath.Add(new Location(record.Latitude, record.Longitude));
            HistoryMap.MapElements.Add(route);
        }
        foreach (var cell in viewModel.HeatCells)
        {
            // Relative sample density, not a claim about time spent or GPS precision.
            Color color = cell.NormalizedIntensity < 0.34 ? Color.FromArgb("#7800A6D6") :
                cell.NormalizedIntensity < 0.67 ? Color.FromArgb("#90F2AC38") :
                Color.FromArgb("#A6DD4054");
            HistoryMap.MapElements.Add(new Circle
            {
                Center = new Location(cell.CenterLatitude, cell.CenterLongitude),
                Radius = Distance.FromMeters(cell.RadiusMeters),
                FillColor = color,
                StrokeColor = Colors.Transparent,
                StrokeWidth = 0
            });
        }

        // Center once on history/first sample; later updates preserve manual pan/zoom.
        if (!hasCentered)
        {
            if (viewModel.HasDemo) ShowDemoDrive();
            else if (viewModel.LatestRecord is { } latest)
                CenterMap(new Location(latest.Latitude, latest.Longitude));
        }
        if (viewModel.SampleCount == 0) hasCentered = false;
    }

    private void CenterMap(Location location)
    {
        if (!LocationSampleFilter.HasValidCoordinates(location.Latitude, location.Longitude)) return;
        HistoryMap.MoveToRegion(MapSpan.FromCenterAndRadius(location, Distance.FromMeters(600)));
        hasCentered = true;
    }

    private void ShowDemoDrive()
    {
        var demo = viewModel.DemoRecords;
        if (demo.Count == 0) return;
        double minLatitude = demo.Min(row => row.Latitude), maxLatitude = demo.Max(row => row.Latitude);
        double minLongitude = demo.Min(row => row.Longitude), maxLongitude = demo.Max(row => row.Longitude);
        HistoryMap.MoveToRegion(new MapSpan(
            new Location((minLatitude + maxLatitude) / 2, (minLongitude + maxLongitude) / 2),
            Math.Max(0.02, (maxLatitude - minLatitude) * 1.4),
            Math.Max(0.02, (maxLongitude - minLongitude) * 1.4)));
        hasCentered = true;
    }
}
