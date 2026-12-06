using EmployeesApi.Contracts;
using EmployeesApi.Data;
using EmployeesApi.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EmployeesApi.Controllers
{
    /// <summary>
    /// Shared CRUD for lookup entities (departments, roles): unique names, employee counts,
    /// and refusal to delete an item that employees still reference.
    /// </summary>
    [ApiController]
    [Authorize]
    public abstract class NamedItemController<T> : ControllerBase where T : class, INamedEntity, new()
    {
        protected readonly ApiDbContext DbContext;

        protected NamedItemController(ApiDbContext dbContext) => DbContext = dbContext;

        /// <summary>Human-readable singular name, used in error messages.</summary>
        protected abstract string ItemLabel { get; }

        private DbSet<T> Set => DbContext.Set<T>();

        private IQueryable<NamedItemResponse> Project(IQueryable<T> query) =>
            query.Select(x => new NamedItemResponse(x.Id, x.Name, x.Employees.Count, x.CreatedAt, x.UpdatedAt));

        [HttpGet]
        public async Task<IEnumerable<NamedItemResponse>> GetAll() =>
            await Project(Set.AsNoTracking().OrderBy(x => x.Name)).ToListAsync();

        [HttpGet("{id:int}")]
        public async Task<ActionResult<NamedItemResponse>> Get(int id)
        {
            var item = await Project(Set.AsNoTracking().Where(x => x.Id == id)).FirstOrDefaultAsync();
            return item == null ? NotFound() : item;
        }

        [HttpPost]
        public async Task<ActionResult<NamedItemResponse>> Post(NamedItemRequest request)
        {
            var name = request.Name.Trim();
            if (await NameTaken(name, null))
            {
                return Problem(statusCode: StatusCodes.Status409Conflict, title: $"A {ItemLabel} named '{name}' already exists.");
            }

            var item = new T { Name = name };
            Set.Add(item);
            await DbContext.SaveChangesAsync();

            return CreatedAtAction(nameof(Get), new { id = item.Id },
                new NamedItemResponse(item.Id, item.Name, 0, item.CreatedAt, item.UpdatedAt));
        }

        [HttpPut("{id:int}")]
        public async Task<ActionResult<NamedItemResponse>> Put(int id, NamedItemRequest request)
        {
            var item = await Set.FindAsync(id);
            if (item == null)
            {
                return NotFound();
            }

            var name = request.Name.Trim();
            if (await NameTaken(name, id))
            {
                return Problem(statusCode: StatusCodes.Status409Conflict, title: $"A {ItemLabel} named '{name}' already exists.");
            }

            item.Name = name;
            await DbContext.SaveChangesAsync();
            return await Get(id);
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id)
        {
            var item = await Set.FindAsync(id);
            if (item == null)
            {
                return NotFound();
            }

            var inUse = await Set.Where(x => x.Id == id).Select(x => x.Employees.Count).SingleAsync();
            if (inUse > 0)
            {
                return Problem(statusCode: StatusCodes.Status409Conflict,
                    title: $"This {ItemLabel} still has {inUse} employee(s). Reassign them before deleting it.");
            }

            Set.Remove(item);
            await DbContext.SaveChangesAsync();
            return NoContent();
        }

        private Task<bool> NameTaken(string name, int? exceptId) =>
            Set.AnyAsync(x => x.Name == name && (exceptId == null || x.Id != exceptId));
    }

    [Route("api/[controller]")]
    public class DepartmentsController : NamedItemController<Department>
    {
        public DepartmentsController(ApiDbContext dbContext) : base(dbContext) { }
        protected override string ItemLabel => "department";
    }

    [Route("api/[controller]")]
    public class RolesController : NamedItemController<Role>
    {
        public RolesController(ApiDbContext dbContext) : base(dbContext) { }
        protected override string ItemLabel => "role";
    }
}
