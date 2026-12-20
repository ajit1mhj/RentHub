using System;
using System.Collections.Generic;
using System.Text;
using RentHub.Domain.Enums;

namespace RentHub.Application.DTOs.Assets;

public record AssetDto(
    Guid Id,
    Guid OrganizationId,
    Guid BranchId,
    Guid CategoryId,
    string AssetCode,
    string Name,
    string? Description,
    decimal DailyRate,
    decimal SecurityDeposit,
    AssetStatus Status,
    string? Brand,
    string? Model,
    string? SerialNumber,
    AssetCondition Condition,
    DateOnly? PurchaseDate,
    decimal? PurchasePrice,
    Guid? PrimaryImageId
);