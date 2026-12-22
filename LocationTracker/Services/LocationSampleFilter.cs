using LocationTracker.Models;

namespace LocationTracker.Services;

public static class LocationSampleFilter
{
    public static bool HasValidCoordinates(double latitude, double longitude) =>
        double.IsFinite(latitude) && double.IsFinite(longitude) &&
        latitude is >= -90 and <= 90 && longitude is >= -180 and <= 180;

    public static bool IsValid(LocationRecord record) =>
        HasValidCoordinates(record.Latitude, record.Longitude) &&
        record.TimestampUtc != default && record.TimestampUtc.Kind == DateTimeKind.Utc &&
        (record.AccuracyMeters is null ||
         (double.IsFinite(record.AccuracyMeters.Value) && record.AccuracyMeters >= 0));

    public static bool ShouldAccept(LocationRecord candidate, LocationRecord? previous)
    {
        if (!IsValid(candidate)) return false;
        if (previous is null) return true;
        var elapsed = candidate.TimestampUtc - previous.TimestampUtc;
        if (elapsed <= TimeSpan.Zero) return false;
        // Brief provider bursts should not artificially increase density.
        return elapsed >= TimeSpan.FromSeconds(5) || DistanceMeters(previous, candidate) >= 3;
    }

    private static double DistanceMeters(LocationRecord a, LocationRecord b)
    {
        const double toRadians = Math.PI / 180;
        double lat = (b.Latitude - a.Latitude) * toRadians;
        double lon = (b.Longitude - a.Longitude) * toRadians;
        double h = Math.Pow(Math.Sin(lat / 2), 2) +
            Math.Cos(a.Latitude * toRadians) * Math.Cos(b.Latitude * toRadians) *
            Math.Pow(Math.Sin(lon / 2), 2);
        return 2 * 6371008.8 * Math.Asin(Math.Sqrt(Math.Clamp(h, 0, 1)));
    }
}
