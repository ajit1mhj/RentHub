using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using RentHub.Application.Common;
using RentHub.Application.DTOs.Assets;
using RentHub.Application.Interfaces;
using RentHub.Domain.Entities;
using RentHub.Domain.Enums;
using RentHub.Infrastructure.Data;
using System.Linq.Expressions;
using System.Data;

namespace RentHub.Infrastructure.Services;

public class AssetService : IAssetService
{
    private readonly RentHubDbContext _context;
    private readonly ICurrentTenant _currentTenant;

    public AssetService(
        RentHubDbContext context,
        ICurrentTenant currentTenant)
    {
        _context = context;
        _currentTenant = currentTenant;
    }

    private Guid GetOrganizationId()
    {
        return _currentTenant.OrganizationId
            ?? throw new InvalidOperationException(
                "Organization context is missing.");
    }

    private IQueryable<Asset> TenantAssets()
    {
        var organizationId = GetOrganizationId();

        return _context.Assets.Where(
            x => x.OrganizationId == organizationId);
    }

    private static readonly Expression<Func<Asset, AssetDto>>
     Projection = x => new AssetDto(
         x.Id,
         x.OrganizationId,
         x.BranchId,
         x.CategoryId,
         x.AssetCode,
         x.Name,
         x.Description,
         x.DailyRate,
         x.SecurityDeposit,
         x.Status,
         x.Brand,
         x.Model,
         x.SerialNumber,
         x.Condition,
         x.PurchaseDate,
         x.PurchasePrice,
         x.Images
             .Where(i => i.IsPrimary)
             .Select(i => (Guid?)i.Id)
             .FirstOrDefault());
    // Search, filtering and pagination
    public async Task<PagedResult<AssetDto>> GetAllAsync(
        AssetQueryDto query,
        CancellationToken cancellationToken = default)
    {
        var assets = TenantAssets().AsNoTracking();

    if (!string.IsNullOrWhiteSpace(query.Search))
{
    var search = query.Search.Trim();

    assets = assets.Where(x =>
        x.Name.Contains(search) ||
        x.AssetCode.Contains(search) ||
        (x.Brand != null && x.Brand.Contains(search)) ||
        (x.Model != null && x.Model.Contains(search)) ||
        (x.SerialNumber != null &&
            x.SerialNumber.Contains(search)));
}

        if (query.BranchId.HasValue)
        {
            assets = assets.Where(x =>
                x.BranchId == query.BranchId.Value);
        }

        if (query.CategoryId.HasValue)
        {
            assets = assets.Where(x =>
                x.CategoryId == query.CategoryId.Value);
        }

        if (query.Status.HasValue)
        {
            assets = assets.Where(x =>
                x.Status == query.Status.Value);
        }

        var totalCount = await assets.CountAsync(
            cancellationToken);

        var items = await assets
            .OrderBy(x => x.Name)
            .ThenBy(x => x.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(Projection)
            .ToListAsync(cancellationToken);
        
        return new PagedResult<AssetDto>(
            items,
            query.Page,
            query.PageSize,
            totalCount);
    }

    // Get individual asset
    public async Task<AssetDto?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        return await TenantAssets()
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(Projection)
            .FirstOrDefaultAsync(cancellationToken);
    }

    // Create asset
    public async Task<AssetResult> CreateAsync(
        SaveAssetDto request,
        CancellationToken cancellationToken = default)
    {
        var asset = new Asset
        {
            Id = Guid.NewGuid(),
            OrganizationId = GetOrganizationId(),
            Status = AssetStatus.Active
        };

        return await SaveAssetAsync(
            asset, request, true, cancellationToken);
    }

    // Update asset
    public async Task<AssetResult> UpdateAsync(
        Guid id,
        SaveAssetDto request,
        CancellationToken cancellationToken = default)
    {
        var asset = await TenantAssets()
            .FirstOrDefaultAsync(
                x => x.Id == id,
                cancellationToken);

        if (asset == null)
            return new AssetResult(
                AssetOperationStatus.NotFound);

        return await SaveAssetAsync(
            asset, request, false, cancellationToken);

    }

    // Shared create and update logic
    private async Task<AssetResult> SaveAssetAsync(
        Asset asset,
        SaveAssetDto request,
        bool isNew,
        CancellationToken cancellationToken)
    {
        var organizationId = asset.OrganizationId;

        var branchExists = await _context.Branches.AnyAsync(
            x => x.Id == request.BranchId &&
                 x.OrganizationId == organizationId,
            cancellationToken);

        if (!branchExists)
            return new AssetResult(
                AssetOperationStatus.InvalidBranch);

        var categoryExists = await _context.Categories.AnyAsync(
            x => x.Id == request.CategoryId &&
                 x.OrganizationId == organizationId,
            cancellationToken);

        if (!categoryExists)
            return new AssetResult(
                AssetOperationStatus.InvalidCategory);

        var assetCode = request.AssetCode.Trim();

        var duplicateExists = await TenantAssets().AnyAsync(
            x => x.AssetCode == assetCode &&
                 x.Id != asset.Id,
            cancellationToken);

        if (duplicateExists)
            return new AssetResult(
                AssetOperationStatus.DuplicateCode);

        asset.BranchId = request.BranchId;
        asset.CategoryId = request.CategoryId;
        asset.AssetCode = assetCode;
        asset.Name = request.Name.Trim();
        asset.Description = request.Description?.Trim();
        asset.DailyRate = request.DailyRate;
        asset.SecurityDeposit = request.SecurityDeposit;
        asset.Brand = request.Brand?.Trim();
        asset.Model = request.Model?.Trim();
        asset.SerialNumber = request.SerialNumber?.Trim();
        asset.Condition = request.Condition;
        asset.PurchaseDate = request.PurchaseDate;
        asset.PurchasePrice = request.PurchasePrice;

        if (isNew)
        {
            _context.Assets.Add(asset);
        }
        else
        {
            asset.UpdatedAtUtc = DateTimeOffset.UtcNow;
        }

        try
        {
            await _context.SaveChangesAsync(
                cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new AssetResult(
                AssetOperationStatus.NotFound);
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException
            { Number: 2601 or 2627 })
        {
            return new AssetResult(
                AssetOperationStatus.DuplicateCode);
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException
            { Number: 547 })
        {
            return new AssetResult(
                AssetOperationStatus.InvalidReference);
        }

        return new AssetResult(
            AssetOperationStatus.Success,
           await MapToDtoAsync(asset, cancellationToken));
    }

    // Update asset status
    public async Task<AssetResult> UpdateStatusAsync(
        Guid id,
        AssetStatus status,
        CancellationToken cancellationToken = default)
    {
        var asset = await TenantAssets()
            .FirstOrDefaultAsync(
                x => x.Id == id,
                cancellationToken);

        if (asset == null)
            return new AssetResult(
                AssetOperationStatus.NotFound);

        asset.Status = status;
        asset.UpdatedAtUtc = DateTimeOffset.UtcNow;

        try
        {
            await _context.SaveChangesAsync(
                cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new AssetResult(
                AssetOperationStatus.NotFound);
        }

        return new AssetResult(
            AssetOperationStatus.Success,
           await MapToDtoAsync(asset, cancellationToken));
    }

    // Delete asset
    public async Task<AssetOperationStatus> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var asset = await TenantAssets()
            .FirstOrDefaultAsync(
                x => x.Id == id,
                cancellationToken);

        if (asset == null)
            return AssetOperationStatus.NotFound;

        _context.Assets.Remove(asset);

        try
        {
            await _context.SaveChangesAsync(
                cancellationToken);

            return AssetOperationStatus.Success;
        }
        catch (DbUpdateConcurrencyException)
        {
            return AssetOperationStatus.NotFound;
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException
            { Number: 547 })
        {
            return AssetOperationStatus.InUse;
        }
    }

    private async Task<AssetDto> MapToDtoAsync(
    Asset asset,
    CancellationToken cancellationToken)
    {
        var primaryImageId = await _context.AssetImages
            .AsNoTracking()
            .Where(x => x.AssetId == asset.Id &&
                        x.OrganizationId == asset.OrganizationId &&
                        x.IsPrimary)
            .Select(x => (Guid?)x.Id)
            .FirstOrDefaultAsync(cancellationToken);

        return new AssetDto(
            asset.Id,
            asset.OrganizationId,
            asset.BranchId,
            asset.CategoryId,
            asset.AssetCode,
            asset.Name,
            asset.Description,
            asset.DailyRate,
            asset.SecurityDeposit,
            asset.Status,
            asset.Brand,
            asset.Model,
            asset.SerialNumber,
            asset.Condition,
            asset.PurchaseDate,
            asset.PurchasePrice,
            primaryImageId);
    }
}