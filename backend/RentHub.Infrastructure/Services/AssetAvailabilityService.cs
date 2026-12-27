using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.EntityFrameworkCore;
using RentHub.Application.Common;
using RentHub.Application.DTOs.Reservations;
using RentHub.Application.Interfaces;
using RentHub.Domain.Enums;
using RentHub.Infrastructure.Data;

namespace RentHub.Infrastructure.Services;

public class AssetAvailabilityService
    : IAssetAvailabilityService
{
    private readonly RentHubDbContext _context;
    private readonly ICurrentTenant _currentTenant;

    public AssetAvailabilityService(
        RentHubDbContext context,
        ICurrentTenant currentTenant)
    {
        _context = context;
        _currentTenant = currentTenant;
    }

    public async Task<PagedResult<AvailableAssetDto>>
        GetAvailableAsync(
            AvailabilityQueryDto query,
            CancellationToken cancellationToken = default)
    {
        var organizationId = _currentTenant.OrganizationId
            ?? throw new UnauthorizedAccessException(
                "Organization context is missing.");

        var error = ReservationRules.ValidateDateRange(
            query.StartDate,
            query.EndDate);

        if (error != null)
        {
            throw new ArgumentException(error, nameof(query));
        }

        var startDate = query.StartDate!.Value;
        var endDate = query.EndDate!.Value;
        var today = ReservationRules.Today();

        // Get active assets belonging to the current organization
        var assets = _context.Assets
            .AsNoTracking()
            .Where(x =>
                x.OrganizationId == organizationId &&
                x.Status == AssetStatus.Active);

        // Exclude assets that are already reserved
        assets = assets.Where(asset =>
            !_context.ReservationAssetDays.Any(day =>
                day.OrganizationId == organizationId &&
                day.AssetId == asset.Id &&
                day.RentalDate >= startDate &&
                day.RentalDate < endDate));

        // Exclude checked-out assets that are due or overdue
        assets = assets.Where(asset =>
            !_context.ReservationItems.Any(item =>
                item.OrganizationId == organizationId &&
                item.AssetId == asset.Id &&
                item.Reservation.Status ==
                    ReservationStatus.CheckedOut &&
                item.Reservation.EndDate <= today));

        // Branch filter
        if (query.BranchId.HasValue)
        {
            assets = assets.Where(x =>
                x.BranchId == query.BranchId.Value);
        }

        // Category filter
        if (query.CategoryId.HasValue)
        {
            assets = assets.Where(x =>
                x.CategoryId == query.CategoryId.Value);
        }

        // Search
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();

            assets = assets.Where(x =>
                x.Name.Contains(search) ||
                x.AssetCode.Contains(search) ||
                (x.Brand != null &&
                    x.Brand.Contains(search)) ||
                (x.Model != null &&
                    x.Model.Contains(search)));
        }


        // Exclude assets that are currently under maintenance
        assets = assets.Where(asset =>
    !_context.MaintenanceRecords.Any(maintenance =>
        maintenance.OrganizationId == organizationId &&
        maintenance.AssetId == asset.Id &&
        maintenance.ClosedAtUtc == null));


        // Pagination
        var page = Math.Max(query.Page, 1);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var totalCount = await assets.CountAsync(
            cancellationToken);

        var offset = (long)(page - 1) * pageSize;

        if (offset >= totalCount)
        {
            return new PagedResult<AvailableAssetDto>(
                Array.Empty<AvailableAssetDto>(),
                page,
                pageSize,
                totalCount);
        }

        var items = await assets
            .OrderBy(x => x.Name)
            .ThenBy(x => x.Id)
            .Skip((int)offset)
            .Take(pageSize)
            .Select(x => new AvailableAssetDto(
                x.Id,
                x.BranchId,
                x.CategoryId,
                x.AssetCode,
                x.Name,
                x.DailyRate,
                x.SecurityDeposit,
                x.Images
                    .Where(i => i.IsPrimary)
                    .Select(i => (Guid?)i.Id)
                    .FirstOrDefault()
            ))
            .ToListAsync(cancellationToken);

        return new PagedResult<AvailableAssetDto>(
            items,
            page,
            pageSize,
            totalCount);
    }
}