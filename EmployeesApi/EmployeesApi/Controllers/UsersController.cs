using EmployeesApi.Contracts;
using EmployeesApi.Data;
using EmployeesApi.Models;
using EmployeesApi.Services;
using EmployeesApi.Utility;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EmployeesApi.Controllers
{
    /// <summary>
    /// Application users (people who can sign in). Creating users requires an authenticated
    /// user: open self-registration would give anyone full access to employee data.
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class UsersController : ControllerBase
    {
        private readonly ApiDbContext _dbContext;
        private readonly ICurrentUser _currentUser;

        public UsersController(ApiDbContext dbContext, ICurrentUser currentUser)
        {
            _dbContext = dbContext;
            _currentUser = currentUser;
        }

        [HttpGet]
        public async Task<IEnumerable<UserResponse>> GetUsers()
        {
            var users = await _dbContext.Users.AsNoTracking().OrderBy(u => u.Name).ToListAsync();
            return users.Select(UserResponse.From);
        }

        [HttpGet("{id:int}")]
        public async Task<ActionResult<UserResponse>> GetUser(int id)
        {
            var user = await _dbContext.Users.FindAsync(id);
            return user == null ? NotFound() : UserResponse.From(user);
        }

        [HttpPost]
        public async Task<ActionResult<UserResponse>> PostUser(UserCreateRequest request)
        {
            var email = request.Email.Trim().ToLowerInvariant();
            if (await _dbContext.Users.AnyAsync(u => u.Email == email))
            {
                return Problem(statusCode: StatusCodes.Status409Conflict, title: "A user with this email already exists.");
            }

            PasswordHash.CreatePasswordHash(request.Password, out var hash, out var salt);
            var user = new User { Name = request.Name.Trim(), Email = email, PasswordHash = hash, PasswordSalt = salt };

            _dbContext.Users.Add(user);
            await _dbContext.SaveChangesAsync();

            return CreatedAtAction(nameof(GetUser), new { id = user.Id }, UserResponse.From(user));
        }

        [HttpPut("{id:int}")]
        public async Task<ActionResult<UserResponse>> PutUser(int id, UserUpdateRequest request)
        {
            var user = await _dbContext.Users.FindAsync(id);
            if (user == null)
            {
                return NotFound();
            }

            var email = request.Email.Trim().ToLowerInvariant();
            if (await _dbContext.Users.AnyAsync(u => u.Email == email && u.Id != id))
            {
                return Problem(statusCode: StatusCodes.Status409Conflict, title: "A user with this email already exists.");
            }

            user.Name = request.Name.Trim();
            user.Email = email;
            if (!string.IsNullOrEmpty(request.Password))
            {
                PasswordHash.CreatePasswordHash(request.Password, out var hash, out var salt);
                user.PasswordHash = hash;
                user.PasswordSalt = salt;
            }

            await _dbContext.SaveChangesAsync();
            return UserResponse.From(user);
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> DeleteUser(int id)
        {
            if (id == _currentUser.Id)
            {
                return Problem(statusCode: StatusCodes.Status409Conflict, title: "You cannot delete your own account.");
            }

            var user = await _dbContext.Users.FindAsync(id);
            if (user == null)
            {
                return NotFound();
            }

            _dbContext.Users.Remove(user);
            await _dbContext.SaveChangesAsync();
            return NoContent();
        }
    }
}
