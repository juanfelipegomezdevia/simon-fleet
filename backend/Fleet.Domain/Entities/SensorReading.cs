namespace Fleet.Domain.Entities;

public class SensorReading
{
    public long Id { get; set; }
    public int DeviceId { get; set; }
    public DateTime Timestamp { get; set; }   // siempre UTC
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public double SpeedKmh { get; set; }
    public double FuelLiters { get; set; }
    public double TemperatureC { get; set; }
}