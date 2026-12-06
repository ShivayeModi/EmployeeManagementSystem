namespace EmployeesApi.Models
{
    /// <summary>Entities whose CreatedAt / UpdatedAt are maintained by ApiDbContext.</summary>
    public interface ITimestamped
    {
        DateTime CreatedAt { get; set; }
        DateTime UpdatedAt { get; set; }
    }
}
