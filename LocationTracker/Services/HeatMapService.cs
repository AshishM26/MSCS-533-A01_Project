using LocationTracker.Models;

namespace LocationTracker.Services;

public sealed class HeatMapService
{
    private const double EarthRadiusMeters = 6371008.8;
    public double CellSizeMeters { get; }

    public HeatMapService(double cellSizeMeters = 75)
    {
        if (!double.IsFinite(cellSizeMeters) || cellSizeMeters < 10 || cellSizeMeters > 10000)
            throw new ArgumentOutOfRangeException(nameof(cellSizeMeters));
        CellSizeMeters = cellSizeMeters;
    }

    public IReadOnlyList<HeatCell> BuildCells(IEnumerable<LocationRecord> records)
    {
        // Fixed bands keep the grid stable across reloads. Longitude width follows
        // each band's circumference, avoiding a Mercator polar singularity.
        int bands = (int)Math.Ceiling(Math.PI * EarthRadiusMeters / CellSizeMeters);
        var counts = new Dictionary<(int Row, int Column), (int Count, int Columns)>();
        foreach (var record in records)
        {
            if (!LocationSampleFilter.HasValidCoordinates(record.Latitude, record.Longitude)) continue;
            int row = Math.Min(bands - 1, (int)Math.Floor((record.Latitude + 90) / 180 * bands));
            double centerLatitude = (row + 0.5) / bands * 180 - 90;
            int columns = Math.Max(1, (int)Math.Round(2 * Math.PI * EarthRadiusMeters *
                Math.Cos(centerLatitude * Math.PI / 180) / CellSizeMeters));
            double wrappedLongitude = (record.Longitude + 180) % 360;
            int column = Math.Min(columns - 1, (int)Math.Floor(wrappedLongitude / 360 * columns));
            var key = (row, column);
            counts[key] = (counts.GetValueOrDefault(key).Count + 1, columns);
        }

        if (counts.Count == 0) return [];
        int max = counts.Values.Max(value => value.Count);
        return counts.OrderBy(pair => pair.Key.Row).ThenBy(pair => pair.Key.Column)
            .Select(pair => new HeatCell(
                (pair.Key.Row + 0.5) / bands * 180 - 90,
                (pair.Key.Column + 0.5) / pair.Value.Columns * 360 - 180,
                pair.Value.Count, (double)pair.Value.Count / max, CellSizeMeters * 0.72))
            .ToArray();
    }
}
