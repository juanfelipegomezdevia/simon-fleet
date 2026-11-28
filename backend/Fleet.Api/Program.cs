using Fleet.Api.Auth;
using Fleet.Domain.Auth;
using Fleet.Domain.Entities;
using Fleet.Domain.Readings;
using Fleet.Infrastructure;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<FleetDbContext>(o =>
    o.UseSqlite(builder.Configuration.GetConnectionString("Default")));

builder.Services.AddSingleton<IPasswordHasher, PasswordHasher>();
builder.Services.AddSingleton<IJwtService>(_ => new JwtService(new JwtOptions
{
    Secret = builder.Configuration["Jwt:Secret"]!,
    Issuer = builder.Configuration["Jwt:Issuer"] ?? "simon-fleet",
    Lifetime = TimeSpan.FromMinutes(builder.Configuration.GetValue("Jwt:LifetimeMinutes", 60))
}));

builder.Services.AddAuthentication(JwtAuthenticationHandler.SchemeName)
    .AddScheme<AuthenticationSchemeOptions, JwtAuthenticationHandler>(
        JwtAuthenticationHandler.SchemeName, null);

builder.Services.AddAuthorizationBuilder()
    .AddPolicy("AdminOnly", policy => policy.RequireRole("Admin"));

builder.Services.AddOpenApi();

var app = builder.Build();

// Seed al arrancar
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();
    await DbSeeder.SeedAsync(db, scope.ServiceProvider.GetRequiredService<IPasswordHasher>());
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();

app.MapPost("/api/auth/login", async (LoginRequest req, FleetDbContext db,
    IPasswordHasher hasher, IJwtService jwt) =>
{
    var user = await db.Users.FirstOrDefaultAsync(u => u.Username == req.Username);

    if (user is null || !hasher.Verify(req.Password, user.PasswordHash))
        return Results.Unauthorized();

    var token = jwt.Generate(new JwtClaims(user.Id.ToString(), user.Username, user.Role));
    return Results.Ok(new LoginResponse(token, user.Username, user.Role.ToString()));
});

app.MapGet("/api/me", (ClaimsPrincipal user) => Results.Ok(new
{
    id = user.FindFirstValue(ClaimTypes.NameIdentifier),
    username = user.Identity!.Name,
    role = user.FindFirstValue(ClaimTypes.Role)
})).RequireAuthorization();

app.MapGet("/api/admin/ping", () => Results.Ok(new { message = "pong, eres admin" }))
   .RequireAuthorization("AdminOnly");



app.MapPost("/api/readings", async (ReadingRequest req, FleetDbContext db) =>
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

    return Results.Created($"/api/readings/{reading.Id}", new { reading.Id });
}).RequireAuthorization("AdminOnly");


app.Run();

public record LoginRequest(string Username, string Password);
public record LoginResponse(string Token, string Username, string Role);

public record ReadingRequest(
    string DeviceCode,
    double Latitude,
    double Longitude,
    double SpeedKmh,
    double FuelLiters,
    double TemperatureC,
    DateTime? Timestamp);