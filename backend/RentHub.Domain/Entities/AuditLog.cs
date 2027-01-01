using System;
using System.Collections.Generic;
using System.Text;
using RentHub.Domain.Enums;

namespace RentHub.Domain.Entities;

public class AuditLog
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid OrganizationId { get; set; }

    public Guid ActorUserId { get; set; }

    public string EntityType { get; set; } = string.Empty;

    public Guid EntityId { get; set; }

    public AuditAction Action { get; set; }

    public string? ChangedProperties { get; set; }

    public string? PreviousStatus { get; set; }

    public string? NewStatus { get; set; }

    public DateTimeOffset OccurredAtUtc { get; set; }
        = DateTimeOffset.UtcNow;

    public Guid? RelatedAssetId { get; set; }

    public Guid? RelatedReservationId { get; set; }

    public Guid? RelatedCustomerId { get; set; }
}