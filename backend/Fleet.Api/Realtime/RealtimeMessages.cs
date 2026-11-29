using Fleet.Api.Endpoints;

namespace Fleet.Api.Realtime;

public record PredictionDto(string Status, double? ConsumptionLitersPerHour, double? AutonomyHours);

// Prediction es null para usuarios no admin
public record ReadingMessage(
    string Type, int DeviceId, string DeviceCode, string DeviceName,
    ReadingDto Reading, PredictionDto? Prediction);

// Action: "Open" o "Resolve". Solo se envía a admins
public record AlertMessage(
    string Type, string Action, int DeviceId, string DeviceCode, string DeviceName,
    double FuelLiters, double AutonomyHours, DateTime At);