using System;
using System.Collections.Generic;
using System.Text;
using RentHub.Application.Common;
using RentHub.Application.DTOs.Assets;
using RentHub.Domain.Enums;

namespace RentHub.Application.Interfaces;

public interface IAssetService
{
    Task<PagedResult<AssetDto>> GetAllAsync(
        AssetQueryDto query,
        CancellationToken cancellationToken = default);

    Task<AssetDto?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<AssetResult> CreateAsync(
        SaveAssetDto request,
        CancellationToken cancellationToken = default);

    Task<AssetResult> UpdateAsync(
        Guid id,
        SaveAssetDto request,
        CancellationToken cancellationToken = default);

    Task<AssetResult> UpdateStatusAsync(
        Guid id,
        AssetStatus status,
        CancellationToken cancellationToken = default);

    Task<AssetOperationStatus> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}