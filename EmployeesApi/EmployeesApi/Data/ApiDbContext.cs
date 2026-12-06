using System.Text.Json;
using EmployeesApi.Models;
using EmployeesApi.Services;
using Microsoft.EntityFrameworkCore;

namespace EmployeesApi.Data
{
    public class ApiDbContext : DbContext
    {
        private static readonly HashSet<string> RedactedProperties = new() { nameof(User.PasswordHash), nameof(User.PasswordSalt) };

        private readonly ICurrentUser _currentUser;

        public ApiDbContext(DbContextOptions<ApiDbContext> options, ICurrentUser currentUser = null) : base(options)
        {
            _currentUser = currentUser;
        }

        public DbSet<Employee> Employees { get; set; }
        public DbSet<Department> Departments { get; set; }
        public DbSet<Role> Roles { get; set; }
        public DbSet<AuditLog> AuditLogs { get; set; }
        public DbSet<User> Users { get; set; }

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            // All timestamps are stored as UTC; mark them as such when read back so they
            // serialize with a trailing 'Z' and browsers don't mistake them for local time.
            configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        }

        private class UtcDateTimeConverter : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime, DateTime>
        {
            public UtcDateTimeConverter() : base(v => v.ToUniversalTime(), v => DateTime.SpecifyKind(v, DateTimeKind.Utc)) { }
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Department>(e =>
            {
                e.Property(d => d.Name).HasMaxLength(100).IsRequired();
                e.HasIndex(d => d.Name).IsUnique();
            });

            modelBuilder.Entity<Role>(e =>
            {
                e.Property(r => r.Name).HasMaxLength(100).IsRequired();
                e.HasIndex(r => r.Name).IsUnique();
            });

            modelBuilder.Entity<Employee>(e =>
            {
                e.Property(x => x.FirstName).HasMaxLength(100).IsRequired();
                e.Property(x => x.LastName).HasMaxLength(100).IsRequired();
                e.Property(x => x.Email).HasMaxLength(256).IsRequired();
                e.Property(x => x.Phone).HasMaxLength(30);
                e.HasIndex(x => x.Email).IsUnique();
                // A department/role in use cannot be deleted out from under its employees.
                e.HasOne(x => x.Department).WithMany(d => d.Employees).HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(x => x.Role).WithMany(r => r.Employees).HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<User>(e =>
            {
                e.Property(u => u.Name).HasMaxLength(100).IsRequired();
                e.Property(u => u.Email).HasMaxLength(256).IsRequired();
                e.Property(u => u.PasswordHash).IsRequired();
                e.Property(u => u.PasswordSalt).IsRequired();
                e.HasIndex(u => u.Email).IsUnique();
            });

            modelBuilder.Entity<AuditLog>(e =>
            {
                e.Property(a => a.EntityName).HasMaxLength(100).IsRequired();
                e.Property(a => a.Action).HasMaxLength(20).IsRequired();
                e.Property(a => a.UserEmail).HasMaxLength(256);
                e.HasIndex(a => a.Timestamp);
                e.HasIndex(a => new { a.EntityName, a.EntityId });
            });
        }

        public override int SaveChanges(bool acceptAllChangesOnSuccess) =>
            SaveChangesAsync(acceptAllChangesOnSuccess).GetAwaiter().GetResult();

        public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
        {
            ApplyTimestamps();
            var pending = CaptureAuditEntries();
            if (pending.Count == 0)
            {
                return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
            }

            // Generated ids for new rows only exist after the first save, so audit rows are written
            // in a second save. Both run in one transaction so a change is never stored unaudited.
            var ownsTransaction = Database.IsRelational() && Database.CurrentTransaction == null;
            await using var tx = ownsTransaction ? await Database.BeginTransactionAsync(cancellationToken) : null;

            var result = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);

            var now = DateTime.UtcNow;
            foreach (var p in pending)
            {
                AuditLogs.Add(new AuditLog
                {
                    EntityName = p.EntityName,
                    EntityId = p.EntityId(),
                    Action = p.Action,
                    ChangedData = JsonSerializer.Serialize(p.Changes),
                    Timestamp = now,
                    UserId = _currentUser?.Id,
                    UserEmail = _currentUser?.Email,
                });
            }
            await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);

            if (tx != null)
            {
                await tx.CommitAsync(cancellationToken);
            }
            return result;
        }

        private void ApplyTimestamps()
        {
            var now = DateTime.UtcNow;
            foreach (var entry in ChangeTracker.Entries<ITimestamped>())
            {
                if (entry.State == EntityState.Added)
                {
                    entry.Entity.CreatedAt = now;
                    entry.Entity.UpdatedAt = now;
                }
                else if (entry.State == EntityState.Modified)
                {
                    entry.Property(e => e.CreatedAt).IsModified = false; // never overwritten by an update
                    entry.Entity.UpdatedAt = now;
                }
            }
        }

        private record PendingAudit(string EntityName, string Action, List<AuditChange> Changes, Func<int> EntityId);

        public record AuditChange(string Property, string OldValue, string NewValue);

        private List<PendingAudit> CaptureAuditEntries()
        {
            var result = new List<PendingAudit>();
            foreach (var entry in ChangeTracker.Entries())
            {
                if (entry.Entity is AuditLog || entry.State is EntityState.Detached or EntityState.Unchanged)
                {
                    continue;
                }

                var changes = new List<AuditChange>();
                foreach (var prop in entry.Properties)
                {
                    var name = prop.Metadata.Name;
                    if (prop.Metadata.IsPrimaryKey() || name is nameof(ITimestamped.CreatedAt) or nameof(ITimestamped.UpdatedAt))
                    {
                        continue;
                    }

                    string oldValue = entry.State == EntityState.Added ? null : Format(prop.OriginalValue);
                    string newValue = entry.State == EntityState.Deleted ? null : Format(prop.CurrentValue);
                    if (entry.State == EntityState.Modified && (!prop.IsModified || oldValue == newValue))
                    {
                        continue;
                    }

                    if (RedactedProperties.Contains(name))
                    {
                        oldValue = oldValue == null ? null : "***";
                        newValue = newValue == null ? null : "***";
                    }
                    changes.Add(new AuditChange(name, oldValue, newValue));
                }

                if (entry.State == EntityState.Modified && changes.Count == 0)
                {
                    continue;
                }

                var action = entry.State switch
                {
                    EntityState.Added => "Create",
                    EntityState.Deleted => "Delete",
                    _ => "Update",
                };
                var pk = entry.Properties.First(p => p.Metadata.IsPrimaryKey());
                result.Add(new PendingAudit(entry.Metadata.ClrType.Name, action, changes, () => Convert.ToInt32(pk.CurrentValue)));
            }
            return result;
        }

        private static string Format(object value) => value switch
        {
            null => null,
            DateTime dt => dt.ToString("O"),
            DateOnly d => d.ToString("yyyy-MM-dd"),
            byte[] => "***",
            _ => Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture),
        };
    }
}
