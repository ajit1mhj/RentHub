using System;
using System.Collections.Generic;
using System.Text;
namespace RentHub.Application.DTOs.Reservations;

public record AvailableAssetDto(
    Guid Id,
    Guid BranchId,
    Guid CategoryId,
    string AssetCode,
    string Name,
    decimal DailyRate,
    decimal SecurityDeposit,
    Guid? PrimaryImageId
);