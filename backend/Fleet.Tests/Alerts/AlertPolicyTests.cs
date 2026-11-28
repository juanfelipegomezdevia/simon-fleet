using Fleet.Domain.Alerts;
using Fleet.Domain.Fuel;
using Xunit;

namespace Fleet.Tests.Alerts;

public class AlertPolicyTests
{
    private static FuelPrediction P(PredictionStatus s) => new(s, 6, 0.8, 5);

    [Fact]
    public void NoActiveAlert_AlertPrediction_Opens() =>
        Assert.Equal(AlertAction.Open, AlertPolicy.Decide(P(PredictionStatus.Alert), false, false));

    [Fact]
    public void ActiveAlert_StillAlert_DoesNothing_NoDuplicates() =>
        Assert.Equal(AlertAction.None, AlertPolicy.Decide(P(PredictionStatus.Alert), true, false));

    [Fact]
    public void NoActiveAlert_OkPrediction_DoesNothing() =>
        Assert.Equal(AlertAction.None, AlertPolicy.Decide(P(PredictionStatus.Ok), false, false));

    [Fact]
    public void ActiveAlert_OkPrediction_Resolves() =>
        Assert.Equal(AlertAction.Resolve, AlertPolicy.Decide(P(PredictionStatus.Ok), true, false));

    [Fact]
    public void ActiveAlert_InsufficientData_WithoutRefuel_DoesNothing() =>
        Assert.Equal(AlertAction.None, AlertPolicy.Decide(P(PredictionStatus.InsufficientData), true, false));

    [Fact]
    public void ActiveAlert_InsufficientData_AfterRefuel_Resolves() =>
        Assert.Equal(AlertAction.Resolve, AlertPolicy.Decide(P(PredictionStatus.InsufficientData), true, true));

    [Fact]
    public void ActiveAlert_NotConsuming_DoesNothing() =>
        Assert.Equal(AlertAction.None, AlertPolicy.Decide(P(PredictionStatus.NotConsuming), true, false));

    private static readonly DateTime T0 = new(2026, 11, 28, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void DetectRefuel_BigJumpUp_ReturnsTrue()
    {
        var samples = new[] { new FuelSample(T0, 4), new FuelSample(T0.AddMinutes(10), 40) };
        Assert.True(AlertPolicy.DetectRefuel(samples, 3.0));
    }

    [Fact]
    public void DetectRefuel_SmallNoise_ReturnsFalse()
    {
        var samples = new[] { new FuelSample(T0, 10), new FuelSample(T0.AddMinutes(10), 10.5) };
        Assert.False(AlertPolicy.DetectRefuel(samples, 3.0));
    }

    [Fact]
    public void DetectRefuel_SingleSample_ReturnsFalse() =>
        Assert.False(AlertPolicy.DetectRefuel([new FuelSample(T0, 10)], 3.0));
}