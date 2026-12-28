using System;
using System.Collections.Generic;
using System.Text;
using RentHub.Domain.Enums;

namespace RentHub.Application.DTOs.Maintenance;

public record MaintenanceListItemDto(
    Guid Id,
    Guid AssetId,
    string AssetCode,
    string AssetName,
    string MaintenanceCode,
    MaintenanceType Type,
    MaintenanceStatus Status,
    string Title,
    string? VendorName,
    DateOnly? ExpectedCompletionDate,
    AssetStatus CurrentAssetStatus,
    decimal? ActualCost,
    AssetCondition? ResultCondition,
    bool? PassedInspection,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? StartedAtUtc,
    DateTimeOffset? ClosedAtUtc,
    bool IsOverdue
);