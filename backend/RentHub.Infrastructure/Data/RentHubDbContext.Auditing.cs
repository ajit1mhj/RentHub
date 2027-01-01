using Microsoft.EntityFrameworkCore;
using RentHub.Domain.Entities;
using RentHub.Domain.Enums;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace RentHub.Infrastructure.Data;

public partial class RentHubDbContext
{
    // Entities that require automatic audit logging

    private static readonly HashSet<Type> AuditedEntityTypes =
        new()
        {
            typeof(Branch),
            typeof(Category),
            typeof(Asset),
            typeof(AssetImage),
            typeof(Customer),
            typeof(Reservation),
            typeof(ReservationItem),
            typeof(Invoice),
            typeof(PaymentTransaction),
            typeof(AssetMaintenance)
        };

    // Create audit records before saving changes

    private List<AuditLog> CreateAuditLogs()
    {
        ChangeTracker.DetectChanges();

        // Prevent editing or deleting existing audit records

        var modifiedAuditLogs =
            ChangeTracker.Entries<AuditLog>()
                .Any(x =>
                    x.State == EntityState.Modified ||
                    x.State == EntityState.Deleted);

        if (modifiedAuditLogs)
        {
            throw new InvalidOperationException(
                "Audit logs cannot be modified or deleted.");
        }

        var logs = new List<AuditLog>();

        var organizationId = _currentTenant.OrganizationId;
        var userId = _currentTenant.UserId;

        // Skip unauthenticated operations

        if (organizationId == null ||
            userId == null ||
            organizationId == Guid.Empty ||
            userId == Guid.Empty)
        {
            return logs;
        }

        var entries = ChangeTracker.Entries()
            .Where(x =>
                AuditedEntityTypes.Contains(
                    x.Metadata.ClrType) &&
                (x.State == EntityState.Added ||
                 x.State == EntityState.Modified ||
                 x.State == EntityState.Deleted))
            .ToList();

        var now = DateTimeOffset.UtcNow;

        foreach (var entry in entries)
        {
            // Verify entity organization

            var organizationProperty =
                entry.Property("OrganizationId");

            var entityOrganizationId =
                entry.State == EntityState.Deleted
                    ? organizationProperty.OriginalValue
                    : organizationProperty.CurrentValue;

            if (entityOrganizationId is not Guid tenantId ||
                tenantId != organizationId.Value)
            {
                throw new InvalidOperationException(
                    "Invalid entity organization.");
            }

            // Prevent changing an entity's organization

            if (entry.State == EntityState.Modified &&
                !Equals(
                    organizationProperty.OriginalValue,
                    organizationProperty.CurrentValue))
            {
                throw new InvalidOperationException(
                    "Entity organization cannot be changed.");
            }

            // Retrieve entity ID

            var entityIdProperty =
                entry.Property("Id");

            var entityIdValue =
                entry.State == EntityState.Deleted
                    ? entityIdProperty.OriginalValue
                    : entityIdProperty.CurrentValue;

            if (entityIdValue is not Guid entityId ||
                entityId == Guid.Empty)
            {
                throw new InvalidOperationException(
                    "Audited entity must have a valid ID.");
            }

            // Determine audit action

            var action = entry.State switch
            {
                EntityState.Added =>
                    AuditAction.Created,

                EntityState.Modified =>
                    AuditAction.Updated,

                EntityState.Deleted =>
                    AuditAction.Deleted,

                _ => throw new InvalidOperationException(
                    "Invalid entity state.")
            };

            string? changedProperties = null;
            string? previousStatus = null;
            string? newStatus = null;

            // Record modified property names

            if (entry.State == EntityState.Modified)
            {
                var properties = entry.Properties
                    .Where(x =>
                        x.IsModified &&
                        x.Metadata.Name != "UpdatedAtUtc" &&
                        x.Metadata.Name != "RowVersion")
                    .Select(x => x.Metadata.Name)
                    .OrderBy(x => x)
                    .ToArray();

                // Ignore technical timestamp-only changes

                if (properties.Length == 0)
                {
                    continue;
                }

                changedProperties =
                    string.Join(",", properties);

                // Capture enum status changes

                var statusProperty =
                    entry.Properties.FirstOrDefault(
                        x => x.Metadata.Name == "Status" &&
                             x.IsModified);

                if (statusProperty != null &&
                    statusProperty.OriginalValue is Enum oldStatus &&
                    statusProperty.CurrentValue is Enum currentStatus &&
                    !oldStatus.Equals(currentStatus))
                {
                    previousStatus = oldStatus.ToString();

                    newStatus = currentStatus.ToString();
                }
            }

            // Create audit record

            logs.Add(new AuditLog
            {
                Id = Guid.NewGuid(),

                OrganizationId = organizationId.Value,

                ActorUserId = userId.Value,

                EntityType = entry.Metadata.ClrType.Name,

                EntityId = entityId,

                Action = action,

                ChangedProperties = changedProperties,

                PreviousStatus = previousStatus,

                NewStatus = newStatus,

                // Related asset

                RelatedAssetId = entry.Entity switch
                {
                    Asset => entityId,

                    AssetImage or
                    ReservationItem or
                    AssetMaintenance =>
                        ReadAuditGuid(entry, "AssetId"),

                    _ => null
                },

                // Related reservation

                RelatedReservationId = entry.Entity switch
                {
                    Reservation => entityId,

                    ReservationItem or
                    Invoice or
                    PaymentTransaction =>
                        ReadAuditGuid(entry, "ReservationId"),

                    _ => null
                },

                // Related customer

                RelatedCustomerId = entry.Entity switch
                {
                    Customer => entityId,

                    Reservation =>
                        ReadAuditGuid(entry, "CustomerId"),

                    _ => null
                },

                OccurredAtUtc = now
            });
        }

        return logs;
    }

    // SYNCHRONOUS SAVE

    public override int SaveChanges(
        bool acceptAllChangesOnSuccess)
    {
        var logs = CreateAuditLogs();

        try
        {
            AuditLogs.AddRange(logs);

            return base.SaveChanges(
                acceptAllChangesOnSuccess);
        }
        catch
        {
            // Remove generated audit records from tracking
            // if saving fails

            foreach (var log in logs)
            {
                Entry(log).State = EntityState.Detached;
            }

            throw;
        }
    }

    // ASYNCHRONOUS SAVE

    public override async Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        var logs = CreateAuditLogs();

        try
        {
            AuditLogs.AddRange(logs);

            return await base.SaveChangesAsync(
                acceptAllChangesOnSuccess,
                cancellationToken);
        }
        catch
        {
            foreach (var log in logs)
            {
                Entry(log).State = EntityState.Detached;
            }

            throw;
        }
    }
    public void AddEmployeeSecurityAudit(
    Guid organizationId,
    Guid actorUserId,
    Guid employeeId,
    AuditAction action,
    string? previousStatus = null,
    string? newStatus = null)
    {
        if (organizationId == Guid.Empty ||
            actorUserId == Guid.Empty ||
            employeeId == Guid.Empty)
        {
            throw new ArgumentException(
                "Invalid security audit context.");
        }

        if (action is not (
            AuditAction.EmployeeCreated or
            AuditAction.EmployeeInvited or
            AuditAction.InvitationResent or
            AuditAction.InvitationAccepted or
            AuditAction.RoleChanged or
            AuditAction.AccountActivated or
            AuditAction.AccountDeactivated or
            AuditAction.PasswordReset or
            AuditAction.LoginAuthenticated))
        {
            throw new ArgumentException(
                "Invalid security audit action.");
        }

        AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),

            OrganizationId = organizationId,

            ActorUserId = actorUserId,

            EntityType = "Employee",

            EntityId = employeeId,

            Action = action,

            PreviousStatus = previousStatus,

            NewStatus = newStatus,

            OccurredAtUtc = DateTimeOffset.UtcNow
        });
    }
    private static Guid? ReadAuditGuid(
    EntityEntry entry,
    string propertyName)
    {
        var property = entry.Property(propertyName);

        var value = entry.State == EntityState.Deleted
            ? property.OriginalValue
            : property.CurrentValue;

        return value is Guid id && id != Guid.Empty
            ? id
            : null;
    }
}