using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;

namespace EmployeesApi.Tests;

/// <summary>Boots the real API against a private in-memory SQLite database.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public const string AdminEmail = "admin@test.local";
    public const string AdminPassword = "Admin-Pass-123";

    private readonly string _connectionString = $"Data Source=file:emp-{Guid.NewGuid():N}?mode=memory&cache=shared";
    private readonly SqliteConnection _keepAlive;

    public ApiFactory()
    {
        // A shared-cache in-memory database lives only while a connection to it is open.
        _keepAlive = new SqliteConnection(_connectionString);
        _keepAlive.Open();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Database:Provider", "Sqlite");
        builder.UseSetting("ConnectionStrings:DefaultConnection", _connectionString);
        builder.UseSetting("Jwt:Key", "integration-test-signing-key-0123456789-abcdef");
        builder.UseSetting("Seed:AdminEmail", AdminEmail);
        builder.UseSetting("Seed:AdminPassword", AdminPassword);
        builder.UseSetting("RateLimiting:LoginPermitsPerMinute", "1000");
        builder.UseSetting("UseHttpsRedirection", "false");
    }

    public async Task<HttpClient> CreateAuthenticatedClientAsync(string email = AdminEmail, string password = AdminPassword)
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        response.EnsureSuccessStatusCode();
        var login = await response.Content.ReadFromJsonAsync<LoginDto>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login!.Token);
        return client;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _keepAlive.Dispose();
        }
    }
}

public record LoginDto(string Token, DateTime ExpiresAt, UserDto User);
public record UserDto(int Id, string Name, string Email);
public record NamedItemDto(int Id, string Name, int EmployeeCount);
public record EmployeeDto(int Id, string FirstName, string LastName, string Email, string? Phone, DateOnly HireDate,
    int DepartmentId, string DepartmentName, int RoleId, string RoleName, DateTime CreatedAt, DateTime UpdatedAt);
public record AuditLogDto(int Id, string EntityName, int EntityId, string Action, string ChangedData, int? UserId, string? UserEmail);
public record PagedDto<T>(List<T> Items, int Page, int PageSize, int TotalCount);
