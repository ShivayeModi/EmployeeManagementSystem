using System.Net;
using System.Net.Http.Json;

namespace EmployeesApi.Tests;

public class AuthTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public AuthTests(ApiFactory factory) => _factory = factory;

    [Theory]
    [InlineData("/api/employees")]
    [InlineData("/api/departments")]
    [InlineData("/api/roles")]
    [InlineData("/api/users")]
    [InlineData("/api/auditlogs")]
    public async Task Protected_endpoints_require_a_token(string url)
    {
        var response = await _factory.CreateClient().GetAsync(url);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_with_wrong_password_is_rejected()
    {
        var response = await _factory.CreateClient().PostAsJsonAsync("/api/auth/login",
            new { email = ApiFactory.AdminEmail, password = "wrong-password" });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_returns_a_token_that_identifies_the_user()
    {
        var client = await _factory.CreateAuthenticatedClientAsync();
        var me = await client.GetFromJsonAsync<UserDto>("/api/auth/me");
        Assert.Equal(ApiFactory.AdminEmail, me!.Email);
    }

    [Fact]
    public async Task Anonymous_users_cannot_create_accounts()
    {
        var response = await _factory.CreateClient().PostAsJsonAsync("/api/users",
            new { name = "Intruder", email = "intruder@test.local", password = "password123" });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task User_responses_never_include_password_material()
    {
        var client = await _factory.CreateAuthenticatedClientAsync();
        var json = await client.GetStringAsync("/api/users");
        Assert.DoesNotContain("password", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task New_user_can_sign_in_and_token_dies_when_user_is_deleted()
    {
        var admin = await _factory.CreateAuthenticatedClientAsync();
        var created = await admin.PostAsJsonAsync("/api/users",
            new { name = "Temp", email = "temp@test.local", password = "temp-pass-123" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var user = await created.Content.ReadFromJsonAsync<UserDto>();

        var temp = await _factory.CreateAuthenticatedClientAsync("temp@test.local", "temp-pass-123");
        Assert.Equal(HttpStatusCode.OK, (await temp.GetAsync("/api/employees")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/users/{user!.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await temp.GetAsync("/api/employees")).StatusCode);
    }

    [Fact]
    public async Task Users_cannot_delete_themselves()
    {
        var client = await _factory.CreateAuthenticatedClientAsync();
        var me = await client.GetFromJsonAsync<UserDto>("/api/auth/me");
        Assert.Equal(HttpStatusCode.Conflict, (await client.DeleteAsync($"/api/users/{me!.Id}")).StatusCode);
    }
}
