using System.Net;
using System.Net.Http.Json;

const string BaseUrl = "https://localhost:7212";
const int TickSeconds = 3;

using var http = new HttpClient { BaseAddress = new Uri(BaseUrl) };
var random = new Random();

// Los códigos deben coincidir con los dispositivos del seed
var vehicles = new List<Vehicle>
{
    new("DEV-7F3A-XC54", tank: 60, fuel: 58, ratePerHour: 55, centerLat: 4.711, centerLon: -74.072),
    new("DEV-91BC-QW21", tank: 60, fuel: 60, ratePerHour: 70, centerLat: 4.650, centerLon: -74.100),
    new("DEV-4D2E-LK88", tank: 45, fuel: 40, ratePerHour: 20, centerLat: 4.760, centerLon: -74.040),
};

if (!await LoginAsync())
    return;

Console.WriteLine($"Simulando {vehicles.Count} vehículos cada {TickSeconds}s. Presiona R para recargar combustible, Ctrl+C para salir.\n");

while (true)
{
    if (Console.KeyAvailable && Console.ReadKey(true).Key == ConsoleKey.R)
    {
        vehicles.ForEach(v => v.Refuel());
        Console.WriteLine(">>> Recarga de combustible en todos los vehículos <<<");
    }

    foreach (var v in vehicles)
    {
        v.Advance(TickSeconds, random);
        await SendAsync(v);
    }

    await Task.Delay(TimeSpan.FromSeconds(TickSeconds));
}

async Task<bool> LoginAsync()
{
    var res = await http.PostAsJsonAsync("/api/auth/login", new { username = "admin", password = "Admin123!" });
    if (!res.IsSuccessStatusCode)
    {
        Console.WriteLine($"Login falló ({(int)res.StatusCode}). ¿Está corriendo la API en {BaseUrl}?");
        return false;
    }

    var body = await res.Content.ReadFromJsonAsync<LoginResult>();
    http.DefaultRequestHeaders.Authorization = new("Bearer", body!.Token);
    return true;
}

async Task SendAsync(Vehicle v)
{
    var payload = new
    {
        deviceCode = v.Code,
        latitude = Math.Round(v.Latitude, 6),
        longitude = Math.Round(v.Longitude, 6),
        speedKmh = Math.Round(v.SpeedKmh, 1),
        fuelLiters = Math.Round(v.ReportedFuel, 2),
        temperatureC = Math.Round(v.TemperatureC, 1)
    };

    try
    {
        var res = await http.PostAsJsonAsync("/api/readings", payload);

        // Token vencido: nos autenticamos otra vez y reintentamos una sola vez
        if (res.StatusCode == HttpStatusCode.Unauthorized && await LoginAsync())
            res = await http.PostAsJsonAsync("/api/readings", payload);

        if (!res.IsSuccessStatusCode)
        {
            Console.WriteLine($"{v.Code}: error {(int)res.StatusCode} {await res.Content.ReadAsStringAsync()}");
            return;
        }

        var r = await res.Content.ReadFromJsonAsync<ReadingResult>();
        var autonomy = r!.Prediction.AutonomyHours is { } h ? $"{h:F2} h" : "-";
        Console.WriteLine($"{DateTime.Now:HH:mm:ss}  {v.Code}  {v.ReportedFuel,5:F1} L  " +
                          $"autonomía {autonomy,-8} {r.Prediction.Status,-16} alerta: {r.Alert}");
    }
    catch (HttpRequestException e)
    {
        Console.WriteLine($"{v.Code}: no se pudo conectar ({e.Message})");
    }
}

record LoginResult(string Token);
record PredictionResult(string Status, double? AutonomyHours);
record ReadingResult(long Id, PredictionResult Prediction, string Alert);

class Vehicle(string code, double tank, double fuel, double ratePerHour, double centerLat, double centerLon)
{
    private const double Radius = 0.015;   // radio del recorrido en grados (~1.6 km)
    private double _angle = Random.Shared.NextDouble() * Math.PI * 2;
    private double _fuel = fuel;
    private double _noise;

    public string Code { get; } = code;
    public double Latitude { get; private set; } = centerLat;
    public double Longitude { get; private set; } = centerLon;
    public double SpeedKmh { get; private set; }
    public double TemperatureC { get; private set; } = 85;

    // Lo que "mide" el sensor: el valor real más un poco de ruido, sin salir del rango del tanque
    public double ReportedFuel => Math.Clamp(_fuel + _noise, 0, tank);

    public void Refuel() => _fuel = tank;

    public void Advance(int seconds, Random random)
    {
        _fuel = Math.Max(0, _fuel - ratePerHour / 3600.0 * seconds);
        _noise = (random.NextDouble() - 0.5) * 0.02;

        SpeedKmh = _fuel > 0 ? 40 + (random.NextDouble() - 0.5) * 20 : 0;
        TemperatureC = 85 + (random.NextDouble() - 0.5) * 6;

        // distancia recorrida (km) convertida a ángulo sobre el círculo (1 grado ~ 111 km)
        var distanceKm = SpeedKmh * seconds / 3600.0;
        _angle += distanceKm / (Radius * 111.0);

        Latitude = centerLat + Radius * Math.Sin(_angle);
        Longitude = centerLon + Radius * Math.Cos(_angle);
    }
}