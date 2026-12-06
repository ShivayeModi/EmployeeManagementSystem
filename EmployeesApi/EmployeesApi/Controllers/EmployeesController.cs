using EmployeesApi.Contracts;
using EmployeesApi.Data;
using EmployeesApi.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EmployeesApi.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class EmployeesController : ControllerBase
    {
        private readonly ApiDbContext _dbContext;

        public EmployeesController(ApiDbContext dbContext) => _dbContext = dbContext;

        /// <summary>List employees, optionally filtered by a search term, department or role.</summary>
        [HttpGet]
        public async Task<IEnumerable<EmployeeResponse>> GetEmployees(
            [FromQuery] string search = null,
            [FromQuery] int? departmentId = null,
            [FromQuery] int? roleId = null)
        {
            var query = _dbContext.Employees.AsNoTracking().Include(e => e.Department).Include(e => e.Role).AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                // LIKE is case-insensitive on both SQL Server (default collation) and SQLite.
                var pattern = "%" + EscapeLike(search.Trim()) + "%";
                query = query.Where(e =>
                    EF.Functions.Like(e.FirstName, pattern, "\\") ||
                    EF.Functions.Like(e.LastName, pattern, "\\") ||
                    EF.Functions.Like(e.FirstName + " " + e.LastName, pattern, "\\") ||
                    EF.Functions.Like(e.Email, pattern, "\\") ||
                    (e.Phone != null && EF.Functions.Like(e.Phone, pattern, "\\")));
            }
            if (departmentId.HasValue)
            {
                query = query.Where(e => e.DepartmentId == departmentId);
            }
            if (roleId.HasValue)
            {
                query = query.Where(e => e.RoleId == roleId);
            }

            var employees = await query.OrderBy(e => e.LastName).ThenBy(e => e.FirstName).ToListAsync();
            return employees.Select(EmployeeResponse.From);
        }

        [HttpGet("{id:int}")]
        public async Task<ActionResult<EmployeeResponse>> GetEmployee(int id)
        {
            var employee = await LoadAsync(id, tracking: false);
            return employee == null ? NotFound() : EmployeeResponse.From(employee);
        }

        [HttpPost]
        public async Task<ActionResult<EmployeeResponse>> PostEmployee(EmployeeRequest request)
        {
            var problem = await ValidateAsync(request, null);
            if (problem != null)
            {
                return problem;
            }

            var employee = new Employee();
            Apply(employee, request);
            _dbContext.Employees.Add(employee);
            await _dbContext.SaveChangesAsync();

            var created = await LoadAsync(employee.Id, tracking: false);
            return CreatedAtAction(nameof(GetEmployee), new { id = employee.Id }, EmployeeResponse.From(created));
        }

        [HttpPut("{id:int}")]
        public async Task<ActionResult<EmployeeResponse>> PutEmployee(int id, EmployeeRequest request)
        {
            var employee = await _dbContext.Employees.FindAsync(id);
            if (employee == null)
            {
                return NotFound();
            }

            var problem = await ValidateAsync(request, id);
            if (problem != null)
            {
                return problem;
            }

            // Update the tracked entity field by field (rather than attaching the request body),
            // so CreatedAt is preserved and the audit log records only the fields that changed.
            Apply(employee, request);
            await _dbContext.SaveChangesAsync();

            return EmployeeResponse.From(await LoadAsync(id, tracking: false));
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> DeleteEmployee(int id)
        {
            var employee = await _dbContext.Employees.FindAsync(id);
            if (employee == null)
            {
                return NotFound();
            }

            _dbContext.Employees.Remove(employee);
            await _dbContext.SaveChangesAsync();
            return NoContent();
        }

        private static string EscapeLike(string value) =>
            value.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_").Replace("[", @"\[");

        private Task<Employee> LoadAsync(int id, bool tracking)
        {
            var query = _dbContext.Employees.Include(e => e.Department).Include(e => e.Role).AsQueryable();
            if (!tracking)
            {
                query = query.AsNoTracking();
            }
            return query.FirstOrDefaultAsync(e => e.Id == id);
        }

        private static void Apply(Employee employee, EmployeeRequest request)
        {
            employee.FirstName = request.FirstName.Trim();
            employee.LastName = request.LastName.Trim();
            employee.Email = request.Email.Trim().ToLowerInvariant();
            employee.Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();
            employee.HireDate = request.HireDate!.Value;
            employee.DepartmentId = request.DepartmentId!.Value;
            employee.RoleId = request.RoleId!.Value;
        }

        private async Task<ActionResult> ValidateAsync(EmployeeRequest request, int? exceptId)
        {
            var errors = new Dictionary<string, string[]>();
            if (!await _dbContext.Departments.AnyAsync(d => d.Id == request.DepartmentId))
            {
                errors[nameof(request.DepartmentId)] = new[] { "Department does not exist." };
            }
            if (!await _dbContext.Roles.AnyAsync(r => r.Id == request.RoleId))
            {
                errors[nameof(request.RoleId)] = new[] { "Role does not exist." };
            }
            if (errors.Count > 0)
            {
                return ValidationProblem(new ValidationProblemDetails(errors));
            }

            var email = request.Email.Trim().ToLowerInvariant();
            if (await _dbContext.Employees.AnyAsync(e => e.Email == email && e.Id != exceptId))
            {
                return Problem(statusCode: StatusCodes.Status409Conflict, title: "An employee with this email already exists.");
            }
            return null;
        }
    }
}
