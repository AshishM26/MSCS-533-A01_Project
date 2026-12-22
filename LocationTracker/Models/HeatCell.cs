namespace LocationTracker.Models;

public sealed record HeatCell(double CenterLatitude, double CenterLongitude,
    int Count, double NormalizedIntensity, double RadiusMeters);
