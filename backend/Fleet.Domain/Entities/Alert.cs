namespace Fleet.Domain.Entities;

public class Alert
{
    public long Id { get; set; }
    public int DeviceId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }   // null = alerta activa
    public double FuelLiters { get; set; }
    public double AutonomyHours { get; set; }
}