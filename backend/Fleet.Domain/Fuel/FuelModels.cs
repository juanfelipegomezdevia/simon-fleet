namespace Fleet.Domain.Fuel;

public sealed record FuelSample(DateTime Timestamp, double FuelLiters);

public enum PredictionStatus
{
    InsufficientData,   // pocas lecturas: no se puede concluir nada
    NotConsuming,       // el nivel no baja (vehículo detenido)
    Ok,                 // consume y la autonomía supera el umbral
    Alert               // autonomía por debajo del umbral
}

public sealed record FuelPrediction(
    PredictionStatus Status,
    double? ConsumptionLitersPerHour,
    double? AutonomyHours,
    double CurrentFuelLiters)
{
    public bool IsAlert => Status == PredictionStatus.Alert;
}

public sealed class FuelPredictorOptions
{
    public double AlertThresholdHours { get; init; } = 1.0;
    public int MinSamples { get; init; } = 3;
    public TimeSpan MinSpan { get; init; } = TimeSpan.FromSeconds(30);
    public TimeSpan Window { get; init; } = TimeSpan.FromMinutes(15);
    public double RefuelJumpLiters { get; init; } = 3.0;
    public double MinConsumptionLph { get; init; } = 0.1;
}