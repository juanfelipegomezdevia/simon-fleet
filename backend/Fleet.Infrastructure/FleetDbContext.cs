using Fleet.Domain.Auth;
using Fleet.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Fleet.Infrastructure;

public class FleetDbContext(DbContextOptions<FleetDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Device> Devices => Set<Device>();
    public DbSet<SensorReading> Readings => Set<SensorReading>();
    public DbSet<Alert> Alerts => Set<Alert>();
    protected override void ConfigureConventions(ModelConfigurationBuilder c)
    {
        c.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        c.Properties<DateTime?>().HaveConversion<NullableUtcDateTimeConverter>();
    }


    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<User>(e =>
        {
            e.HasIndex(u => u.Username).IsUnique();
            e.Property(u => u.Username).HasMaxLength(50);
        });

        b.Entity<Device>(e =>
        {
            e.HasIndex(d => d.Code).IsUnique();
            e.Property(d => d.Code).HasMaxLength(30);
        });

        b.Entity<SensorReading>(e =>
        {
            // Casi todas las consultas serán "lecturas de este dispositivo ordenadas por tiempo"
            e.HasIndex(r => new { r.DeviceId, r.Timestamp });
            e.HasOne<Device>().WithMany().HasForeignKey(r => r.DeviceId);
        });
        b.Entity<Alert>(e =>
        {
            // Consulta frecuente: "¿este dispositivo tiene una alerta activa?"
            e.HasIndex(a => new { a.DeviceId, a.ResolvedAt });
            e.HasOne<Device>().WithMany().HasForeignKey(a => a.DeviceId);
        });

    }
}

public static class DbSeeder
{
    public static async Task SeedAsync(FleetDbContext db, IPasswordHasher hasher)
    {
        await db.Database.EnsureCreatedAsync();

        if (!await db.Users.AnyAsync())
        {
            db.Users.AddRange(
                new User { Username = "admin", PasswordHash = hasher.Hash("Admin123!"), Role = UserRole.Admin },
                new User { Username = "user", PasswordHash = hasher.Hash("User123!"), Role = UserRole.User });
        }

        if (!await db.Devices.AnyAsync())
        {
            db.Devices.AddRange(
                new Device { Code = "DEV-7F3A-XC54", Name = "Camión 01", TankCapacityLiters = 60 },
                new Device { Code = "DEV-91BC-QW21", Name = "Camión 02", TankCapacityLiters = 60 },
                new Device { Code = "DEV-4D2E-LK88", Name = "Furgón 03", TankCapacityLiters = 45 });
        }

        await db.SaveChangesAsync();
    }
}