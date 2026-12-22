using SQLite;

namespace LocationTracker.Models;

[Table("LocationRecords")]
public sealed class LocationRecord
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    [Indexed]
    public DateTime TimestampUtc { get; set; }
    public double? AccuracyMeters { get; set; }
    // Demo rows must remain distinguishable from device-supplied locations after restart.
    public bool IsDemo { get; set; }
}
