using LocationTracker.Models;

namespace LocationTracker.Services;

public static class DemoDrive
{
    public const string Title = "St. Louis → UC Florence, KY";
    public const string Destination = "UC Northern Kentucky · 410 Meijer Drive, Florence, KY";
    public const string Disclaimer = "DEMO DATA · Not GPS-recorded travel. Times are simulated.";
    public const string Attribution = "Sample geometry: OSRM / OpenStreetMap contributors. Simplified route, not navigation.";

    // Retrieved 2026-09-20 from OSRM's public driving-route service. A public downtown
    // St. Louis point is used, never a home address. UC's address was verified on its
    // contact page; the US Census geocoder located it at 39.010467, -84.637589.
    // The reduced geometry is illustrative: connecting lines may cut road bends.
    private static readonly (double Latitude, double Longitude)[] Points =
    [
        (38.627075, -90.199631), (38.618316, -90.055758),
        (38.595302, -89.949328), (38.575222, -89.926752),
        (38.543617, -89.740473), (38.519249, -89.707161),
        (38.498495, -89.607141), (38.433392, -89.518417),
        (38.392750, -89.381965), (38.386700, -89.135182),
        (38.362519, -89.079956), (38.358386, -89.003952),
        (38.336613, -88.959013), (38.270338, -88.929805),
        (38.266189, -88.314895), (38.239045, -88.185694),
        (38.235466, -88.008485), (38.197903, -87.919186),
        (38.161715, -87.685574), (38.169680, -87.431672),
        (38.201471, -87.241058), (38.202063, -86.831021),
        (38.232970, -86.672443), (38.235338, -86.375279),
        (38.254860, -86.306707), (38.234516, -86.235812),
        (38.239763, -86.119662), (38.301678, -85.852046),
        (38.343625, -85.800323), (38.349746, -85.657440),
        (38.313102, -85.581710), (38.417632, -85.334716),
        (38.652203, -85.115038), (38.656253, -85.053481),
        (38.714294, -84.875703), (38.877078, -84.624124),
        (39.004626, -84.654198), (39.010389, -84.637538)
    ];

    public static IReadOnlyList<LocationRecord> Create(DateTime startUtc)
    {
        if (startUtc == default || startUtc.Kind != DateTimeKind.Utc)
            throw new ArgumentException("A UTC start time is required.", nameof(startUtc));
        return Points.Select((point, index) => new LocationRecord
        {
            Latitude = point.Latitude,
            Longitude = point.Longitude,
            TimestampUtc = startUtc.AddMinutes(index * 8),
            AccuracyMeters = null,
            IsDemo = true
        }).ToArray();
    }
}
