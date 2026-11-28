using Fleet.Domain.Auth;
using Fleet.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Fleet.Infrastructure;

public class FleetDbContext(DbContextOptions<FleetDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<User>(e =>
        {
            e.HasIndex(u => u.Username).IsUnique();
            e.Property(u => u.Username).HasMaxLength(50);
        });
    }
}

public static class DbSeeder
{
    public static async Task SeedAsync(FleetDbContext db, IPasswordHasher hasher)
    {
        await db.Database.EnsureCreatedAsync();
        if (await db.Users.AnyAsync()) return;

        db.Users.AddRange(
            new User { Username = "admin", PasswordHash = hasher.Hash("Admin123!"), Role = UserRole.Admin },
            new User { Username = "user", PasswordHash = hasher.Hash("User123!"), Role = UserRole.User });
        await db.SaveChangesAsync();
    }
}