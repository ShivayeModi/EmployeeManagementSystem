using System.ComponentModel.DataAnnotations;
using EmployeesApi.Models;

namespace EmployeesApi.Contracts
{
    public class EmployeeRequest
    {
        [Required, StringLength(100, MinimumLength = 1)]
        public string FirstName { get; set; }

        [Required, StringLength(100, MinimumLength = 1)]
        public string LastName { get; set; }

        [Required, EmailAddress, StringLength(256)]
        public string Email { get; set; }

        [Phone, StringLength(30)]
        public string Phone { get; set; }

        [Required]
        public DateOnly? HireDate { get; set; }

        [Required, Range(1, int.MaxValue, ErrorMessage = "Select a department.")]
        public int? DepartmentId { get; set; }

        [Required, Range(1, int.MaxValue, ErrorMessage = "Select a role.")]
        public int? RoleId { get; set; }
    }

    public record EmployeeResponse(
        int Id,
        string FirstName,
        string LastName,
        string Email,
        string Phone,
        DateOnly HireDate,
        int DepartmentId,
        string DepartmentName,
        int RoleId,
        string RoleName,
        DateTime CreatedAt,
        DateTime UpdatedAt)
    {
        public static EmployeeResponse From(Employee e) => new(
            e.Id, e.FirstName, e.LastName, e.Email, e.Phone, e.HireDate,
            e.DepartmentId, e.Department?.Name, e.RoleId, e.Role?.Name, e.CreatedAt, e.UpdatedAt);
    }
}
