using System.Security.Claims;
using Fleet.Domain.Auth;
using Fleet.Domain.Privacy;
using Fleet.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Fleet.Api.Endpoints;

public static class QueryEndpoints
{
    public static void MapQueryEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/devices", GetDevices).RequireAuthorization();
        app.MapGet("/api/devices/{id:int}/readings", GetReadings).RequireAuthorization();
        app.MapGet("/api/alerts", GetAlerts).RequireAuthorization("AdminOnly");
    }

    // Si el rol no se reconoce, se asume el de menos privilegios
    private static UserRole RoleOf(ClaimsPrincipal user) =>
        Enum.TryParse<UserRole>(user.FindFirstValue(ClaimTypes.Role), out var role) ? role : UserRole.User;

    private static async Task<IResult> GetDevices(ClaimsPrincipal user, FleetDbContext db)
    {
        var role = RoleOf(user);

        // Una sola consulta: cada dispositivo con su última lectura y si tiene alerta activa
        var rows = await db.Devices
            .OrderBy(d => d.Id)
            .Select(d => new
            {
                d.Id,
                d.Code,
                d.Name,
                d.TankCapacityLiters,
                Last = db.Readings
                    .Where(r => r.DeviceId == d.Id)
                    .OrderByDescending(r => r.Timestamp)
                    .FirstOrDefault(),
                HasActive = db.Alerts.Any(a => a.DeviceId == d.Id && a.ResolvedAt == null)
            })
            .ToListAsync();

        var result = rows.Select(d => new DeviceDto(
            d.Id,
            DeviceCodeMasker.ForRole(d.Code, role),
            d.Name,
            d.TankCapacityLiters,
            d.Last is null ? null : new ReadingDto(
                d.Last.Timestamp, d.Last.Latitude, d.Last.Longitude,
                d.Last.SpeedKmh, d.Last.FuelLiters, d.Last.TemperatureC),
            role == UserRole.Admin ? d.HasActive : null));

        return Results.Ok(result);
    }

    private static async Task<IResult> GetReadings(int id, FleetDbContext db, int? limit, int? minutes)
    {
        if (!await db.Devices.AnyAsync(d => d.Id == id))
            return Results.NotFound(new { error = "Dispositivo no encontrado." });

        var take = Math.Clamp(limit ?? 200, 1, 2000);
        var query = db.Readings.Where(r => r.DeviceId == id);

        if (minutes is > 0)
        {
            var from = DateTime.UtcNow.AddMinutes(-Math.Min(minutes.Value, 60 * 24 * 30));
            query = query.Where(r => r.Timestamp >= from);
        }

        var rows = await query
            .OrderByDescending(r => r.Timestamp)
            .Take(take)
            .Select(r => new ReadingDto(r.Timestamp, r.Latitude, r.Longitude,
                r.SpeedKmh, r.FuelLiters, r.TemperatureC))
            .ToListAsync();

        rows.Reverse(); // las gráficas esperan orden cronológico
        return Results.Ok(rows);
    }

    private static async Task<IResult> GetAlerts(FleetDbContext db, bool? active)
    {
        var query = db.Alerts.AsQueryable();
        if (active == true)
            query = query.Where(a => a.ResolvedAt == null);

        var rows = await query
            .Join(db.Devices, a => a.DeviceId, d => d.Id, (a, d) => new AlertDto(
                a.Id, d.Id, d.Code, d.Name, a.CreatedAt, a.ResolvedAt, a.FuelLiters, a.AutonomyHours))
            .ToListAsync();

        // Solo admin llega aquí, por eso el código es el real (sin enmascarar)
        return Results.Ok(rows.OrderByDescending(a => a.CreatedAt).Take(100));
    }
}

public record ReadingDto(DateTime Timestamp, double Latitude, double Longitude,
    double SpeedKmh, double FuelLiters, double TemperatureC);

public record DeviceDto(int Id, string Code, string Name, double TankCapacityLiters,
    ReadingDto? LastReading, bool? HasActiveAlert);

public record AlertDto(long Id, int DeviceId, string DeviceCode, string DeviceName,
    DateTime CreatedAt, DateTime? ResolvedAt, double FuelLiters, double AutonomyHours);