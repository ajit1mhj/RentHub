using System;
using System.Collections.Generic;
using System.Text;
namespace RentHub.Application.DTOs.Assets;

public enum AssetOperationStatus
{
    Success,
    NotFound,
    DuplicateCode,
    InvalidBranch,
    InvalidCategory,
    InvalidReference,
    InUse
}

public record AssetResult(
    AssetOperationStatus Status,
    AssetDto? Asset = null
);