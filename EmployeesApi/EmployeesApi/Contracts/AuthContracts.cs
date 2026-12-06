using System.ComponentModel.DataAnnotations;

namespace EmployeesApi.Contracts
{
    public class LoginRequest
    {
        [Required, EmailAddress]
        public string Email { get; set; }

        [Required]
        public string Password { get; set; }
    }

    public record LoginResponse(string Token, DateTime ExpiresAt, UserResponse User);
}
