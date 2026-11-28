namespace Fleet.Domain.Readings;

public sealed record ReadingInput(
    double Latitude,
    double Longitude,
    double SpeedKmh,
    double FuelLiters,
    double TemperatureC,
    DateTime Timestamp);

public static class ReadingValidator
{
    private static readonly TimeSpan MaxFutureSkew = TimeSpan.FromMinutes(5);

    public static IReadOnlyList<string> Validate(ReadingInput r, double tankCapacityLiters, DateTime utcNow)
    {
        var errors = new List<string>();

        if (Invalid(r.Latitude) || r.Latitude is < -90 or > 90)
            errors.Add("Latitude debe estar entre -90 y 90.");
        if (Invalid(r.Longitude) || r.Longitude is < -180 or > 180)
            errors.Add("Longitude debe estar entre -180 y 180.");
        if (Invalid(r.SpeedKmh) || r.SpeedKmh is < 0 or > 250)
            errors.Add("SpeedKmh debe estar entre 0 y 250.");
        if (Invalid(r.FuelLiters) || r.FuelLiters < 0 || r.FuelLiters > tankCapacityLiters)
            errors.Add($"FuelLiters debe estar entre 0 y {tankCapacityLiters} (capacidad del tanque).");
        if (Invalid(r.TemperatureC) || r.TemperatureC is < -50 or > 150)
            errors.Add("TemperatureC debe estar entre -50 y 150.");
        if (r.Timestamp > utcNow + MaxFutureSkew)
            errors.Add("Timestamp no puede estar en el futuro.");

        return errors;
    }

    // NaN e infinito pasan las comparaciones normales sin fallar, hay que revisarlos aparte
    private static bool Invalid(double v) => double.IsNaN(v) || double.IsInfinity(v);
}