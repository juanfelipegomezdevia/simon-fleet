using Fleet.Domain.Fuel;
using Xunit;

namespace Fleet.Tests.Fuel;

public class FuelAutonomyPredictorTests
{
    private static readonly DateTime T0 = new(2026, 11, 28, 12, 0, 0, DateTimeKind.Utc);
    private readonly FuelAutonomyPredictor _predictor = new();

    // minutos desde T0 y litros
    private static FuelSample S(double minutes, double liters) => new(T0.AddMinutes(minutes), liters);

    [Fact]
    public void SteadyConsumption_ComputesRateAndAutonomy()
    {
        // 1 L cada 10 min = 6 L/h; quedan 7 L -> 7/6 h
        var p = _predictor.Predict([S(0, 10), S(10, 9), S(20, 8), S(30, 7)]);

        Assert.Equal(PredictionStatus.Ok, p.Status);
        Assert.Equal(6.0, p.ConsumptionLitersPerHour!.Value, 3);
        Assert.Equal(7.0 / 6.0, p.AutonomyHours!.Value, 3);
        Assert.False(p.IsAlert);
    }

    [Fact]
    public void AutonomyBelowOneHour_RaisesAlert()
    {
        // 6 L/h con 5 L restantes -> 0.83 h
        var p = _predictor.Predict([S(0, 8), S(10, 7), S(20, 6), S(30, 5)]);

        Assert.Equal(PredictionStatus.Alert, p.Status);
        Assert.True(p.IsAlert);
        Assert.True(p.AutonomyHours < 1.0);
    }

    [Fact]
    public void TooFewSamples_IsInsufficientData()
    {
        var p = _predictor.Predict([S(0, 10), S(10, 9)]);

        Assert.Equal(PredictionStatus.InsufficientData, p.Status);
        Assert.Null(p.AutonomyHours);
        Assert.False(p.IsAlert);
    }

    [Fact]
    public void SamplesTooCloseInTime_IsInsufficientData()
    {
        // 3 lecturas en 12 segundos: demasiado poco tiempo para medir un consumo
        var p = _predictor.Predict([S(0, 10), S(0.1, 9.9), S(0.2, 9.8)]);

        Assert.Equal(PredictionStatus.InsufficientData, p.Status);
    }

    [Fact]
    public void Refuel_DiscardsReadingsBeforeTheJump()
    {
        // Sube de 4 a 40 L (recarga). Solo cuentan las lecturas desde ahí: 6 L/h
        var p = _predictor.Predict([S(0, 5), S(10, 4), S(20, 40), S(30, 39), S(40, 38)]);

        Assert.Equal(PredictionStatus.Ok, p.Status);
        Assert.Equal(6.0, p.ConsumptionLitersPerHour!.Value, 3);
        Assert.Equal(38.0 / 6.0, p.AutonomyHours!.Value, 3);
    }

    [Fact]
    public void JustAfterRefuel_WaitsForMoreData_InsteadOfAlerting()
    {
        // Solo 2 lecturas tras la recarga: no se concluye nada, y sobre todo no hay alerta
        var p = _predictor.Predict([S(0, 5), S(10, 4), S(20, 40), S(30, 39)]);

        Assert.Equal(PredictionStatus.InsufficientData, p.Status);
        Assert.False(p.IsAlert);
    }

    [Fact]
    public void FuelNotDropping_IsNotConsuming()
    {
        var p = _predictor.Predict([S(0, 30), S(10, 30), S(20, 30)]);

        Assert.Equal(PredictionStatus.NotConsuming, p.Status);
        Assert.Null(p.AutonomyHours);
        Assert.False(p.IsAlert);
    }

    [Fact]
    public void NoisyReadings_StillGiveReasonableRate()
    {
        // Tendencia real cercana a 6 L/h, con ruido de +-0.3 L
        var p = _predictor.Predict([S(0, 30.0), S(10, 29.2), S(20, 28.1), S(30, 26.9), S(40, 26.1)]);

        Assert.Equal(PredictionStatus.Ok, p.Status);
        Assert.InRange(p.ConsumptionLitersPerHour!.Value, 5.5, 6.5);
    }

    [Fact]
    public void EmptyTank_IsImmediateAlert()
    {
        var p = _predictor.Predict([S(0, 2), S(10, 1), S(20, 0)]);

        Assert.Equal(PredictionStatus.Alert, p.Status);
        Assert.Equal(0, p.AutonomyHours);
    }

    [Fact]
    public void UnorderedInput_GivesSameResultAsOrdered()
    {
        var ordered = _predictor.Predict([S(0, 10), S(10, 9), S(20, 8), S(30, 7)]);
        var shuffled = _predictor.Predict([S(20, 8), S(0, 10), S(30, 7), S(10, 9)]);

        Assert.Equal(ordered, shuffled);
    }

    [Fact]
    public void OldReadingsOutsideWindow_AreIgnored()
    {
        // La lectura de hace 80 min (50 L) distorsionaría el cálculo; la ventana de 15 min la excluye
        var p = _predictor.Predict([S(0, 50), S(60, 20), S(65, 19.5), S(70, 19), S(75, 18.5), S(80, 18)]);

        Assert.Equal(6.0, p.ConsumptionLitersPerHour!.Value, 3);
    }

    [Fact]
    public void EmptyList_Throws()
    {
        Assert.Throws<ArgumentException>(() => _predictor.Predict([]));
    }
}