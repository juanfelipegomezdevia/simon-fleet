namespace Fleet.Domain.Entities;

public class Device
{
    public int Id { get; set; }
    public required string Code { get; set; }       // ej: DEV-7F3A-XC54
    public required string Name { get; set; }       // ej: Camión 01
    public double TankCapacityLiters { get; set; }
}