using System;
using System.Collections.Generic;
using System.Text;
namespace RentHub.Application.DTOs.Maintenance;

public record AssetMaintenanceCostDto(
    Guid AssetId,
    string AssetCode,
    string AssetName,
    int CompletedJobs,
    decimal TotalCost
);