using EmployeesApi.Models;
using EmployeesApi.Utility;
using Microsoft.EntityFrameworkCore;

namespace EmployeesApi.Data
{
    /// <summary>
    /// Applies migrations and creates the first admin user when the Users table is empty.
    /// (Replaces HasData seeding, which baked a random salt and DateTime.UtcNow into the model.)
    /// </summary>
    public static class DbSeeder
    {
        public static async Task InitialiseAsync(IServiceProvider services)
        {
            using var scope = services.CreateScope();
            var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
            var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(DbSeeder));
            var db = scope.ServiceProvider.GetRequiredService<ApiDbContext>();

            if (config.GetValue("Database:MigrateOnStartup", true))
            {
                if (db.Database.IsSqlServer())
                {
                    await db.Database.MigrateAsync();
                }
                else
                {
                    // The migrations are SQL Server specific; other providers get the schema created directly.
                    await db.Database.EnsureCreatedAsync();
                }
            }

            if (await db.Users.AnyAsync())
            {
                return;
            }

            var email = config["Seed:AdminEmail"];
            var password = config["Seed:AdminPassword"];
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            {
                logger.LogWarning("No users exist and Seed:AdminEmail / Seed:AdminPassword are not set; nobody can sign in.");
                return;
            }

            PasswordHash.CreatePasswordHash(password, out var hash, out var salt);
            db.Users.Add(new User
            {
                Name = config["Seed:AdminName"] ?? "Administrator",
                Email = email.Trim().ToLowerInvariant(),
                PasswordHash = hash,
                PasswordSalt = salt,
            });
            await db.SaveChangesAsync();
            logger.LogInformation("Seeded initial admin user {Email}.", email);
        }
    }
}
