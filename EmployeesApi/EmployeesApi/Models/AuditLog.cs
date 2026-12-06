namespace EmployeesApi.Models
{
    public class AuditLog
    {
        public int Id { get; set; }
        public string EntityName { get; set; }
        public int EntityId { get; set; }
        /// <summary>Create, Update or Delete.</summary>
        public string Action { get; set; }
        /// <summary>JSON array of { Property, OldValue, NewValue }.</summary>
        public string ChangedData { get; set; }
        public DateTime Timestamp { get; set; }
        /// <summary>Who made the change; null for system changes (e.g. seeding).</summary>
        public int? UserId { get; set; }
        public string UserEmail { get; set; }
    }
}
