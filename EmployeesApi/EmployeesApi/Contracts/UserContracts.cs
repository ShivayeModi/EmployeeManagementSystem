using System.ComponentModel.DataAnnotations;
using EmployeesApi.Models;

namespace EmployeesApi.Contracts
{
    public class UserCreateRequest
    {
        [Required, StringLength(100, MinimumLength = 1)]
        public string Name { get; set; }

        [Required, EmailAddress, StringLength(256)]
        public string Email { get; set; }

        [Required, StringLength(128, MinimumLength = 8)]
        public string Password { get; set; }
    }

    public class UserUpdateRequest
    {
        [Required, StringLength(100, MinimumLength = 1)]
        public string Name { get; set; }

        [Required, EmailAddress, StringLength(256)]
        public string Email { get; set; }

        /// <summary>Optional: leave empty to keep the current password.</summary>
        [StringLength(128, MinimumLength = 8)]
        public string Password { get; set; }
    }

    public record UserResponse(int Id, string Name, string Email, DateTime CreatedAt, DateTime UpdatedAt)
    {
        public static UserResponse From(User u) => new(u.Id, u.Name, u.Email, u.CreatedAt, u.UpdatedAt);
    }
}
