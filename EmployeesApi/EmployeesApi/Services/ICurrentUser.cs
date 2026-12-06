using System.IdentityModel.Tokens.Jwt;

namespace EmployeesApi.Services
{
    /// <summary>Who is making the current request (null when anonymous or outside a request).</summary>
    public interface ICurrentUser
    {
        int? Id { get; }
        string Email { get; }
    }

    public class HttpCurrentUser : ICurrentUser
    {
        private readonly IHttpContextAccessor _accessor;

        public HttpCurrentUser(IHttpContextAccessor accessor) => _accessor = accessor;

        public int? Id =>
            int.TryParse(_accessor.HttpContext?.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var id) ? id : null;

        public string Email => _accessor.HttpContext?.User.FindFirst(JwtRegisteredClaimNames.Email)?.Value;
    }
}
