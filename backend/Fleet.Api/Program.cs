using System.Security.Claims;
using Fleet.Api.Auth;
using Fleet.Api.Endpoints;
using Fleet.Api.Realtime;
using Fleet.Domain.Auth;
using Fleet.Domain.Fuel;
using Fleet.Infrastructure;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;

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

var fuelOptions = new FuelPredictorOptions();
builder.Services.AddSingleton(fuelOptions);
builder.Services.AddSingleton(new FuelAutonomyPredictor(fuelOptions));

builder.Services.AddSingleton<RealtimeHub>();

builder.Services.AddCors(o => o.AddPolicy("Frontend", policy => policy
    .WithOrigins(builder.Configuration.GetSection("Cors:Origins").Get<string[]>()
                 ?? ["http://localhost:4200"])
    .AllowAnyHeader()
    .AllowAnyMethod()));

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
app.UseCors("Frontend");
app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(30) });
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

app.MapIngestEndpoints();
app.MapQueryEndpoints();
app.MapRealtime();

app.Run();

public record LoginRequest(string Username, string Password);
public record LoginResponse(string Token, string Username, string Role);