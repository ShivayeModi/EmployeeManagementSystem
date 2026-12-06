using EmployeesApi.Contracts;
using EmployeesApi.Data;
using EmployeesApi.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EmployeesApi.Controllers
{
    /// <summary>
    /// Read-only: audit entries are written by ApiDbContext. The old POST/PUT/DELETE endpoints
    /// let any caller forge or erase history, which defeats the point of an audit trail.
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class AuditLogsController : ControllerBase
    {
        private readonly ApiDbContext _dbContext;

        public AuditLogsController(ApiDbContext dbContext) => _dbContext = dbContext;

        [HttpGet]
        public async Task<PagedResult<AuditLog>> GetAuditLogs(
            [FromQuery] string entityName = null,
            [FromQuery] int? entityId = null,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 50)
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 200);

            var query = _dbContext.AuditLogs.AsNoTracking();
            if (!string.IsNullOrWhiteSpace(entityName))
            {
                query = query.Where(a => a.EntityName == entityName);
            }
            if (entityId.HasValue)
            {
                query = query.Where(a => a.EntityId == entityId);
            }

            var total = await query.CountAsync();
            var items = await query.OrderByDescending(a => a.Timestamp).ThenByDescending(a => a.Id)
                .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
            return new PagedResult<AuditLog>(items, page, pageSize, total);
        }

        [HttpGet("{id:int}")]
        public async Task<ActionResult<AuditLog>> GetAuditLog(int id)
        {
            var auditLog = await _dbContext.AuditLogs.FindAsync(id);
            return auditLog == null ? NotFound() : auditLog;
        }
    }
}
