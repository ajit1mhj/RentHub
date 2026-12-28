using System;
using System.Collections.Generic;
using System.Text;
using RentHub.Domain.Enums;

namespace RentHub.Application.DTOs.Maintenance;

public record MaintenanceDto(
    Guid Id,
    Guid OrganizationId,
    Guid AssetId,
    string AssetCode,
    string AssetName,
    string MaintenanceCode,
    MaintenanceType Type,
    MaintenanceStatus Status,
    string Title,
    string Description,
    string? VendorName,
    DateOnly? ExpectedCompletionDate,
    AssetStatus PreviousAssetStatus,
    AssetStatus CurrentAssetStatus,
    decimal? ActualCost,
    AssetCondition? ResultCondition,
    string? ResolutionNotes,
    Guid OpenedByUserId,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? StartedAtUtc,
    Guid? StartedByUserId,
    DateTimeOffset? ClosedAtUtc,
    Guid? ClosedByUserId,
    byte[] RowVersion,       
    bool? PassedInspection
);

