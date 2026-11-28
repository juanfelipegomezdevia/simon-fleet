using Fleet.Domain.Readings;
using Xunit;

namespace Fleet.Tests.Readings;

public class ReadingValidatorTests
{
    private static readonly DateTime Now = new(2026, 11, 28, 12, 0, 0, DateTimeKind.Utc);
    private const double Tank = 60;

    private static ReadingInput Valid() => new(4.71, -74.07, 50, 30, 85, Now);

    [Fact]
    public void ValidReading_HasNoErrors()
    {
        Assert.Empty(ReadingValidator.Validate(Valid(), Tank, Now));
    }

    [Fact]
    public void LatitudeOutOfRange_ReturnsError()
    {
        var errors = ReadingValidator.Validate(Valid() with { Latitude = 91 }, Tank, Now);
        Assert.Single(errors);
    }

    [Fact]
    public void FuelAboveTankCapacity_ReturnsError()
    {
        var errors = ReadingValidator.Validate(Valid() with { FuelLiters = 61 }, Tank, Now);
        Assert.Single(errors);
    }

    [Fact]
    public void NegativeFuel_ReturnsError()
    {
        var errors = ReadingValidator.Validate(Valid() with { FuelLiters = -1 }, Tank, Now);
        Assert.Single(errors);
    }

    [Fact]
    public void NaNValue_ReturnsError()
    {
        var errors = ReadingValidator.Validate(Valid() with { SpeedKmh = double.NaN }, Tank, Now);
        Assert.Single(errors);
    }

    [Fact]
    public void TimestampFarInFuture_ReturnsError()
    {
        var errors = ReadingValidator.Validate(Valid() with { Timestamp = Now.AddHours(1) }, Tank, Now);
        Assert.Single(errors);
    }

    [Fact]
    public void MultipleProblems_ReturnsAllErrors()
    {
        var errors = ReadingValidator.Validate(Valid() with { Latitude = 999, SpeedKmh = -5 }, Tank, Now);
        Assert.Equal(2, errors.Count);
    }
}