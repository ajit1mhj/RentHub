using System;
using System.Collections.Generic;
using System.Text;
using RentHub.Domain.Enums;

namespace RentHub.Application.DTOs.AuditLogs;

public record AuditLogDto(
    Guid Id,
    Guid OrganizationId,
    Guid ActorUserId,
    string? ActorName,
    string EntityType,
    Guid EntityId,
    AuditAction Action,
    string? ChangedProperties,
    string? PreviousStatus,
    string? NewStatus,
    DateTimeOffset OccurredAtUtc,

    Guid? RelatedAssetId = null,
    Guid? RelatedReservationId = null,
    Guid? RelatedCustomerId = null
);