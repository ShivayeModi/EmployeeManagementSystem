using System.Net;
using System.Net.Http.Json;

namespace EmployeesApi.Tests;

public class EmployeeTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public EmployeeTests(ApiFactory factory) => _factory = factory;

    private static async Task<int> CreateNamedAsync(HttpClient client, string url, string name)
    {
        var response = await client.PostAsJsonAsync(url, new { name });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<NamedItemDto>())!.Id;
    }

    private static object NewEmployee(string email, int departmentId, int roleId, string lastName = "Tester") => new
    {
        firstName = "Pat",
        lastName,
        email,
        phone = "555-0100",
        hireDate = "2021-03-15",
        departmentId,
        roleId,
    };

    [Fact]
    public async Task Employee_crud_round_trip_is_audited()
    {
        var client = await _factory.CreateAuthenticatedClientAsync();
        var dept = await CreateNamedAsync(client, "/api/departments", "Crud Dept");
        var role = await CreateNamedAsync(client, "/api/roles", "Crud Role");

        // Create
        var createResponse = await client.PostAsJsonAsync("/api/employees", NewEmployee("crud@test.local", dept, role));
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = (await createResponse.Content.ReadFromJsonAsync<EmployeeDto>())!;
        Assert.Equal("Crud Dept", created.DepartmentName);
        Assert.Equal("Crud Role", created.RoleName);
        Assert.Equal(new DateOnly(2021, 3, 15), created.HireDate);

        // Update keeps CreatedAt, bumps UpdatedAt
        var updateResponse = await client.PutAsJsonAsync($"/api/employees/{created.Id}",
            NewEmployee("crud@test.local", dept, role, lastName: "Updated"));
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updated = (await updateResponse.Content.ReadFromJsonAsync<EmployeeDto>())!;
        Assert.Equal("Updated", updated.LastName);
        Assert.Equal(created.CreatedAt, updated.CreatedAt);
        Assert.True(updated.UpdatedAt >= created.UpdatedAt);

        // Delete
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/employees/{created.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/employees/{created.Id}")).StatusCode);

        // Audit trail: create, update (only the changed field), delete, all attributed to the admin.
        var logs = (await client.GetFromJsonAsync<PagedDto<AuditLogDto>>(
            $"/api/auditlogs?entityName=Employee&entityId={created.Id}"))!.Items;
        Assert.Equal(new[] { "Delete", "Update", "Create" }, logs.Select(l => l.Action));
        Assert.All(logs, l => Assert.Equal(ApiFactory.AdminEmail, l.UserEmail));
        Assert.Contains("\"Property\":\"LastName\"", logs[1].ChangedData);
        Assert.DoesNotContain("FirstName", logs[1].ChangedData);
    }

    [Fact]
    public async Task Invalid_employee_is_rejected_with_validation_errors()
    {
        var client = await _factory.CreateAuthenticatedClientAsync();
        var response = await client.PostAsJsonAsync("/api/employees", new { firstName = "", email = "not-an-email" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Email", body);
        Assert.Contains("HireDate", body);
    }

    [Fact]
    public async Task Unknown_department_is_rejected()
    {
        var client = await _factory.CreateAuthenticatedClientAsync();
        var role = await CreateNamedAsync(client, "/api/roles", "Orphan Role");
        var response = await client.PostAsJsonAsync("/api/employees", NewEmployee("orphan@test.local", 9999, role));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Duplicate_email_is_a_conflict()
    {
        var client = await _factory.CreateAuthenticatedClientAsync();
        var dept = await CreateNamedAsync(client, "/api/departments", "Dup Dept");
        var role = await CreateNamedAsync(client, "/api/roles", "Dup Role");
        (await client.PostAsJsonAsync("/api/employees", NewEmployee("dup@test.local", dept, role))).EnsureSuccessStatusCode();

        var again = await client.PostAsJsonAsync("/api/employees", NewEmployee("DUP@test.local", dept, role));
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task Search_and_filters_narrow_the_list()
    {
        var client = await _factory.CreateAuthenticatedClientAsync();
        var deptA = await CreateNamedAsync(client, "/api/departments", "Filter A");
        var deptB = await CreateNamedAsync(client, "/api/departments", "Filter B");
        var role = await CreateNamedAsync(client, "/api/roles", "Filter Role");
        (await client.PostAsJsonAsync("/api/employees", NewEmployee("zed@test.local", deptA, role, "Zebrafish"))).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync("/api/employees", NewEmployee("yak@test.local", deptB, role, "Yakson"))).EnsureSuccessStatusCode();

        var bySearch = await client.GetFromJsonAsync<List<EmployeeDto>>("/api/employees?search=zEbRa");
        Assert.Equal("Zebrafish", Assert.Single(bySearch!).LastName);

        var byDept = await client.GetFromJsonAsync<List<EmployeeDto>>($"/api/employees?departmentId={deptB}");
        Assert.Equal("Yakson", Assert.Single(byDept!).LastName);
    }

    [Fact]
    public async Task Department_in_use_cannot_be_deleted()
    {
        var client = await _factory.CreateAuthenticatedClientAsync();
        var dept = await CreateNamedAsync(client, "/api/departments", "Busy Dept");
        var role = await CreateNamedAsync(client, "/api/roles", "Busy Role");
        (await client.PostAsJsonAsync("/api/employees", NewEmployee("busy@test.local", dept, role))).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.Conflict, (await client.DeleteAsync($"/api/departments/{dept}")).StatusCode);

        var empty = await CreateNamedAsync(client, "/api/departments", "Empty Dept");
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/departments/{empty}")).StatusCode);
    }

    [Fact]
    public async Task Duplicate_department_name_is_a_conflict()
    {
        var client = await _factory.CreateAuthenticatedClientAsync();
        await CreateNamedAsync(client, "/api/departments", "Unique Dept");
        var again = await client.PostAsJsonAsync("/api/departments", new { name = "Unique Dept" });
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task Audit_log_cannot_be_modified_through_the_api()
    {
        var client = await _factory.CreateAuthenticatedClientAsync();
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await client.DeleteAsync("/api/auditlogs/1")).StatusCode);
        Assert.Equal(HttpStatusCode.MethodNotAllowed,
            (await client.PostAsJsonAsync("/api/auditlogs", new { entityName = "Fake" })).StatusCode);
    }
}
