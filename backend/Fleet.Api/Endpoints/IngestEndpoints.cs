using Fleet.Api.Realtime;
using Fleet.Domain.Alerts;
using Fleet.Domain.Auth;
using Fleet.Domain.Entities;
using Fleet.Domain.Fuel;
using Fleet.Domain.Privacy;
using Fleet.Domain.Readings;
using Fleet.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Fleet.Api.Endpoints;

public static class IngestEndpoints
{
    public static void MapIngestEndpoints(this IEndpointRouteBuilder app) =>
        app.MapPost("/api/readings", IngestReading).RequireAuthorization("AdminOnly");

    private static async Task<IResult> IngestReading(
        ReadingRequest req, FleetDbContext db, FuelAutonomyPredictor predictor,
        FuelPredictorOptions fuelOptions, RealtimeHub hub)
    {
        var device = await db.Devices.FirstOrDefaultAsync(d => d.Code == req.DeviceCode);
        if (device is null)
            return Results.NotFound(new { error = $"Dispositivo '{req.DeviceCode}' no existe." });

        var now = DateTime.UtcNow;
        var timestamp = (req.Timestamp ?? now).ToUniversalTime();

        var input = new ReadingInput(req.Latitude, req.Longitude, req.SpeedKmh,
            req.FuelLiters, req.TemperatureC, timestamp);

        var errors = ReadingValidator.Validate(input, device.TankCapacityLiters, now);
        if (errors.Count > 0)
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["reading"] = errors.ToArray() });

        var reading = new SensorReading
        {
            DeviceId = device.Id,
            Timestamp = timestamp,
            Latitude = req.Latitude,
            Longitude = req.Longitude,
            SpeedKmh = req.SpeedKmh,
            FuelLiters = req.FuelLiters,
            TemperatureC = req.TemperatureC
        };
        db.Readings.Add(reading);
        await db.SaveChangesAsync();

        var recent = await db.Readings
            .Where(r => r.DeviceId == device.Id)
            .OrderByDescending(r => r.Timestamp)
            .Take(30)
            .Select(r => new FuelSample(r.Timestamp, r.FuelLiters))
            .ToListAsync();

        var prediction = predictor.Predict(recent);
        var refueled = AlertPolicy.DetectRefuel(recent, fuelOptions.RefuelJumpLiters);

        var active = await db.Alerts
            .FirstOrDefaultAsync(a => a.DeviceId == device.Id && a.ResolvedAt == null);

        var action = AlertPolicy.Decide(prediction, active is not null, refueled);

        if (action == AlertAction.Open)
        {
            db.Alerts.Add(new Alert
            {
                DeviceId = device.Id,
                CreatedAt = now,
                FuelLiters = prediction.CurrentFuelLiters,
                AutonomyHours = prediction.AutonomyHours ?? 0
            });
            await db.SaveChangesAsync();
        }
        else if (action == AlertAction.Resolve)
        {
            active!.ResolvedAt = now;
            await db.SaveChangesAsync();
        }

        // Tiempo real: ya está todo guardado, ahora se avisa a los clientes conectados
        var readingDto = new ReadingDto(reading.Timestamp, reading.Latitude, reading.Longitude,
            reading.SpeedKmh, reading.FuelLiters, reading.TemperatureC);

        hub.Publish(role => new ReadingMessage(
            "reading", device.Id, DeviceCodeMasker.ForRole(device.Code, role), device.Name, readingDto,
            role == UserRole.Admin
                ? new PredictionDto(prediction.Status.ToString(),
                    prediction.ConsumptionLitersPerHour, prediction.AutonomyHours)
                : null));

        if (action != AlertAction.None)
        {
            hub.Publish(role => role == UserRole.Admin
                ? new AlertMessage("alert", action.ToString(), device.Id, device.Code, device.Name,
                    prediction.CurrentFuelLiters, prediction.AutonomyHours ?? 0, now)
                : null);
        }

        return Results.Created($"/api/readings/{reading.Id}", new
        {
            reading.Id,
            prediction = new
            {
                status = prediction.Status.ToString(),
                consumptionLitersPerHour = prediction.ConsumptionLitersPerHour,
                autonomyHours = prediction.AutonomyHours
            },
            alert = action.ToString()
        });
    }
}

public record ReadingRequest(
    string DeviceCode,
    double Latitude,
    double Longitude,
    double SpeedKmh,
    double FuelLiters,
    double TemperatureC,
    DateTime? Timestamp);