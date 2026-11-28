using Fleet.Domain.Fuel;

namespace Fleet.Domain.Alerts;

public enum AlertAction { None, Open, Resolve }

public static class AlertPolicy
{
    public static AlertAction Decide(FuelPrediction prediction, bool hasActiveAlert, bool refueled)
    {
        // Sin alerta abierta: solo se abre si la predicción es de alerta
        if (!hasActiveAlert)
            return prediction.IsAlert ? AlertAction.Open : AlertAction.None;

        // Con alerta abierta: se cierra al recargar o cuando la autonomía vuelve a ser buena.
        // Si sigue en alerta o faltan datos, no se toca (así no hay duplicados).
        if (refueled || prediction.Status == PredictionStatus.Ok)
            return AlertAction.Resolve;

        return AlertAction.None;
    }

    // Justo después de recargar el predictor suele decir "faltan datos",
    // pero la alerta ya no tiene sentido: por eso la recarga se detecta aparte.
    public static bool DetectRefuel(IReadOnlyList<FuelSample> samples, double jumpLiters)
    {
        if (samples.Count < 2) return false;

        var ordered = samples.OrderBy(s => s.Timestamp).ToList();
        return ordered[^1].FuelLiters - ordered[^2].FuelLiters > jumpLiters;
    }
}