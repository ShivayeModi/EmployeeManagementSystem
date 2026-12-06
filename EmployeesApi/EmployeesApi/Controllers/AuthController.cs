using EmployeesApi.Contracts;
using EmployeesApi.Data;
using EmployeesApi.Services;
using EmployeesApi.Utility;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace EmployeesApi.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly ApiDbContext _dbContext;
        private readonly JwtTokenService _tokens;
        private readonly ICurrentUser _currentUser;

        public AuthController(ApiDbContext dbContext, JwtTokenService tokens, ICurrentUser currentUser)
        {
            _dbContext = dbContext;
            _tokens = tokens;
            _currentUser = currentUser;
        }

        /// <summary>Exchange email + password for a JWT bearer token.</summary>
        [HttpPost("login")]
        [AllowAnonymous]
        [EnableRateLimiting(RateLimitPolicies.Login)]
        [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> Login([FromBody] LoginRequest model)
        {
            var email = model.Email.Trim().ToLowerInvariant();
            var user = await _dbContext.Users.FirstOrDefaultAsync(u => u.Email == email);

            if (user == null || !PasswordHash.VerifyPasswordHash(model.Password, user.PasswordHash, user.PasswordSalt))
            {
                return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Invalid email or password.");
            }

            var (token, expiresAt) = _tokens.CreateToken(user);
            return Ok(new LoginResponse(token, expiresAt, UserResponse.From(user)));
        }

        /// <summary>The user the current token belongs to.</summary>
        [HttpGet("me")]
        [Authorize]
        public async Task<ActionResult<UserResponse>> Me()
        {
            var user = await _dbContext.Users.FindAsync(_currentUser.Id);
            return user == null ? Unauthorized() : UserResponse.From(user);
        }
    }
}
