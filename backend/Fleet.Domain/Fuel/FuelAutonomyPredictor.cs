namespace Fleet.Domain.Fuel;

public sealed class FuelAutonomyPredictor(FuelPredictorOptions? options = null)
{
    private readonly FuelPredictorOptions _o = options ?? new();

    public FuelPrediction Predict(IReadOnlyList<FuelSample> samples)
    {
        if (samples.Count == 0)
            throw new ArgumentException("Se requiere al menos una muestra.", nameof(samples));

        var ordered = samples.OrderBy(s => s.Timestamp).ToList();
        var latest = ordered[^1];
        var current = latest.FuelLiters;

        // Tanque vacío: alerta inmediata, no hace falta calcular nada
        if (current <= 0)
            return new FuelPrediction(PredictionStatus.Alert, null, 0, current);

        var relevant = SelectRelevant(ordered, latest.Timestamp);

        if (relevant.Count < _o.MinSamples ||
            relevant[^1].Timestamp - relevant[0].Timestamp < _o.MinSpan)
            return new FuelPrediction(PredictionStatus.InsufficientData, null, null, current);

        var consumption = -SlopePerHour(relevant);   // pendiente negativa = consumo positivo

        if (consumption < _o.MinConsumptionLph)
            return new FuelPrediction(PredictionStatus.NotConsuming, 0, null, current);

        var autonomy = current / consumption;
        var status = autonomy < _o.AlertThresholdHours ? PredictionStatus.Alert : PredictionStatus.Ok;

        return new FuelPrediction(status, consumption, autonomy, current);
    }

    // Aplica la ventana de tiempo y descarta todo lo anterior a la última recarga
    private List<FuelSample> SelectRelevant(List<FuelSample> ordered, DateTime latestTimestamp)
    {
        var windowStart = latestTimestamp - _o.Window;
        var inWindow = ordered.Where(s => s.Timestamp >= windowStart).ToList();

        var start = 0;
        for (var i = 1; i < inWindow.Count; i++)
        {
            if (inWindow[i].FuelLiters - inWindow[i - 1].FuelLiters > _o.RefuelJumpLiters)
                start = i;
        }

        return inWindow.GetRange(start, inWindow.Count - start);
    }

    // Mínimos cuadrados: pendiente de la recta litros = a + b * horas
    private static double SlopePerHour(List<FuelSample> points)
    {
        var t0 = points[0].Timestamp;
        var xs = points.Select(p => (p.Timestamp - t0).TotalHours).ToArray();
        var ys = points.Select(p => p.FuelLiters).ToArray();

        var n = points.Count;
        var sumX = xs.Sum();
        var sumY = ys.Sum();
        var sumXY = xs.Zip(ys, (x, y) => x * y).Sum();
        var sumXX = xs.Sum(x => x * x);

        var denominator = n * sumXX - sumX * sumX;
        return (n * sumXY - sumX * sumY) / denominator;
    }
}