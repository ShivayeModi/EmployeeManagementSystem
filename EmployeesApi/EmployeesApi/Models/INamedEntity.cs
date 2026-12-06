namespace EmployeesApi.Models
{
    /// <summary>A simple lookup (department, role) that employees reference.</summary>
    public interface INamedEntity : ITimestamped
    {
        int Id { get; set; }
        string Name { get; set; }
        ICollection<Employee> Employees { get; set; }
    }
}
