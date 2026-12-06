using System.ComponentModel.DataAnnotations;

namespace EmployeesApi.Contracts
{
    /// <summary>Request body for departments and roles.</summary>
    public class NamedItemRequest
    {
        [Required, StringLength(100, MinimumLength = 1)]
        public string Name { get; set; }
    }

    /// <summary>A department or role, with how many employees reference it.</summary>
    public record NamedItemResponse(int Id, string Name, int EmployeeCount, DateTime CreatedAt, DateTime UpdatedAt);
}
