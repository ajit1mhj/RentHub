using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using RentHub.Application.Common;
using RentHub.Application.DTOs.Maintenance;
using RentHub.Application.Interfaces;
using RentHub.Domain.Entities;
using RentHub.Domain.Enums;
using RentHub.Infrastructure.Data;
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Text;

namespace RentHub.Infrastructure.Services;

public class MaintenanceService : IMaintenanceService
{
    private readonly RentHubDbContext _context;
    private readonly ICurrentTenant _currentTenant;

    public MaintenanceService(
        RentHubDbContext context,
        ICurrentTenant currentTenant)
    {
        _context = context;
        _currentTenant = currentTenant;
    }

    // CREATE MAINTENANCE JOB

    public async Task<MaintenanceResult> CreateAsync(
        CreateMaintenanceDto request,
        CancellationToken cancellationToken = default)
    {
        var organizationId = _currentTenant.OrganizationId;
        var userId = _currentTenant.UserId;

        // Validate tenant and employee

        if (organizationId == null || userId == null)
        {
            return new MaintenanceResult(
                MaintenanceOperationStatus.Unauthorized);
        }

        // Validate asset ID

        if (request.AssetId == Guid.Empty)
        {
            return InvalidRequest(
                "Asset is required.");
        }

        // Validate maintenance type

        if (!Enum.IsDefined(request.Type))
        {
            return InvalidRequest(
                "Invalid maintenance type.");
        }

        // Validate title

        if (string.IsNullOrWhiteSpace(request.Title) ||
            request.Title.Length > 150)
        {
            return InvalidRequest(
                "A valid maintenance title is required.");
        }

        // Validate description

        if (string.IsNullOrWhiteSpace(request.Description) ||
            request.Description.Length > 1000)
        {
            return InvalidRequest(
                "A valid maintenance description is required.");
        }

        // Validate vendor

        if (request.VendorName?.Length > 150)
        {
            return InvalidRequest(
                "Vendor name is too long.");
        }

        // Validate expected completion date

        if (request.ExpectedCompletionDate.HasValue &&
            request.ExpectedCompletionDate.Value <
                ReservationRules.Today())
        {
            return InvalidRequest(
                "Expected completion date cannot be in the past.");
        }

        try
        {
            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable,
                    cancellationToken);

            // Retrieve asset

            var asset = await _context.Assets
                .FirstOrDefaultAsync(
                    x => x.Id == request.AssetId &&
                         x.OrganizationId == organizationId.Value,
                    cancellationToken);

            if (asset == null)
            {
                return new MaintenanceResult(
                    MaintenanceOperationStatus.AssetNotFound);
            }

            // Validate asset status

            if (asset.Status is not
                (
                    AssetStatus.Active or
                    AssetStatus.Damaged or
                    AssetStatus.UnderMaintenance
                ))
            {
                return new MaintenanceResult(
                    MaintenanceOperationStatus.AssetUnavailable,
                    Message:
                        "This asset cannot enter maintenance.");
            }

            // Check for existing maintenance job

            var maintenanceExists =
                await _context.MaintenanceRecords.AnyAsync(
                    x => x.OrganizationId == organizationId.Value &&
                         x.AssetId == asset.Id &&
                         x.ClosedAtUtc == null,
                    cancellationToken);

            if (maintenanceExists)
            {
                return new MaintenanceResult(
                    MaintenanceOperationStatus.AlreadyExists,
                    Message:
                        "This asset already has an active maintenance job.");
            }

            // Check whether asset is physically checked out

            var isCheckedOut =
                await _context.ReservationItems.AnyAsync(
                    x => x.OrganizationId == organizationId.Value &&
                         x.AssetId == asset.Id &&
                         x.CheckedOutAtUtc != null &&
                         x.ReturnedAtUtc == null,
                    cancellationToken);

            if (isCheckedOut)
            {
                return new MaintenanceResult(
                    MaintenanceOperationStatus.AssetUnavailable,
                    Message:
                        "Return the asset before creating a maintenance job.");
            }

            // Check affected confirmed reservations

            var confirmedReservationCount =
                await _context.Reservations.CountAsync(
                    x => x.OrganizationId == organizationId.Value &&
                         x.Status == ReservationStatus.Confirmed &&
                         x.Items.Any(item =>
                             item.AssetId == asset.Id),
                    cancellationToken);

            // Generate maintenance code

            var maintenanceId = Guid.NewGuid();

            var now = DateTimeOffset.UtcNow;

            // Create maintenance record

            var maintenance = new AssetMaintenance
            {
                Id = maintenanceId,

                OrganizationId = organizationId.Value,

                AssetId = asset.Id,

                MaintenanceCode =
                    $"MNT-{maintenanceId:N}".ToUpperInvariant(),

                Type = request.Type,

                Status = MaintenanceStatus.Open,

                Title = request.Title.Trim(),

                Description = request.Description.Trim(),

                VendorName =
                    string.IsNullOrWhiteSpace(request.VendorName)
                        ? null
                        : request.VendorName.Trim(),

                ExpectedCompletionDate =
                    request.ExpectedCompletionDate,

                PreviousAssetStatus = asset.Status,

                OpenedByUserId = userId.Value,

                CreatedAtUtc = now,

                Asset = asset
            };

            // Block asset availability

            asset.Status = AssetStatus.UnderMaintenance;

            asset.UpdatedAtUtc = now;

            // Add maintenance record

            _context.MaintenanceRecords.Add(
                maintenance);

            // Save maintenance and asset changes together

            await _context.SaveChangesAsync(
                cancellationToken);

            var result = MapToDto(maintenance);

            await transaction.CommitAsync(
                cancellationToken);

            return new MaintenanceResult(
                MaintenanceOperationStatus.Success,
                result,
                ConfirmedReservationCount:
                    confirmedReservationCount);
        }
        catch (DbUpdateConcurrencyException)
        {
            return MaintenanceConflict();
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException
            { Number: 2601 or 2627 or 1205 })
        {
            return MaintenanceConflict();
        }
        catch (SqlException ex)
            when (ex.Number is 2601 or 2627 or 1205)
        {
            return MaintenanceConflict();
        }
    }

    // GET MAINTENANCE BY ID

    public async Task<MaintenanceDto?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var organizationId = _currentTenant.OrganizationId;

        if (organizationId == null)
        {
            return null;
        }

        var maintenance =
            await _context.MaintenanceRecords
                .AsNoTracking()
                .Include(x => x.Asset)
                .FirstOrDefaultAsync(
                    x => x.Id == id &&
                         x.OrganizationId == organizationId.Value,
                    cancellationToken);

        return maintenance == null
            ? null
            : MapToDto(maintenance);
    }

    // MAP MAINTENANCE TO DTO

    private static MaintenanceDto MapToDto(
        AssetMaintenance maintenance)
    {
        return new MaintenanceDto(
            maintenance.Id,
            maintenance.OrganizationId,
            maintenance.AssetId,
            maintenance.Asset.AssetCode,
            maintenance.Asset.Name,
            maintenance.MaintenanceCode,
            maintenance.Type,
            maintenance.Status,
            maintenance.Title,
            maintenance.Description,
            maintenance.VendorName,
            maintenance.ExpectedCompletionDate,
            maintenance.PreviousAssetStatus,
            maintenance.Asset.Status,
            maintenance.ActualCost,
            maintenance.ResultCondition,
            maintenance.ResolutionNotes,
            maintenance.OpenedByUserId,
            maintenance.CreatedAtUtc,
            maintenance.StartedAtUtc,
            maintenance.StartedByUserId,
            maintenance.ClosedAtUtc,
            maintenance.ClosedByUserId,
            maintenance.RowVersion,
            maintenance.PassedInspection
        );
    }

    // INVALID REQUEST

    private static MaintenanceResult InvalidRequest(
        string message)
    {
        return new MaintenanceResult(
            MaintenanceOperationStatus.InvalidRequest,
            Message: message);
    }

    // MAINTENANCE CONFLICT

    private static MaintenanceResult MaintenanceConflict()
    {
        return new MaintenanceResult(
            MaintenanceOperationStatus.Conflict,
            Message:
                "Maintenance conflict. Refresh and try again.");

    }

    public Task<MaintenanceResult> StartAsync(
Guid id,
CancellationToken cancellationToken = default)
    {
        return ExecuteTransitionAsync(
            id,
            MaintenanceStatus.Open,
            (maintenance, userId, now) =>
            {
                maintenance.Status =
                    MaintenanceStatus.InProgress;

                maintenance.StartedAtUtc = now;

                maintenance.StartedByUserId = userId;
            },
            cancellationToken);
    }

    public async Task<MaintenanceResult> CompleteAsync(
    Guid id,
    CompleteMaintenanceDto request,
    CancellationToken cancellationToken = default)
    {
        const decimal maxAmount =
            9999999999999999.99m;

        // Validate maintenance cost

        if (!request.ActualCost.HasValue ||
            request.ActualCost.Value < 0 ||
            request.ActualCost.Value > maxAmount ||
            decimal.Round(request.ActualCost.Value, 2) !=
                request.ActualCost.Value)
        {
            return InvalidRequest(
                "Invalid maintenance cost.");
        }

        // Validate resulting condition

        if (!request.ResultCondition.HasValue ||
            !Enum.IsDefined(request.ResultCondition.Value) ||
            request.ResultCondition.Value ==
                AssetCondition.Unknown)
        {
            return InvalidRequest(
                "A valid asset condition is required.");
        }

        // Validate inspection result

        if (!request.PassedInspection.HasValue)
        {
            return InvalidRequest(
                "Inspection result is required.");
        }

        if (request.PassedInspection.Value &&
            request.ResultCondition.Value ==
                AssetCondition.Poor)
        {
            return InvalidRequest(
                "An asset in poor condition cannot pass inspection.");
        }

        // Validate resolution notes

        if (string.IsNullOrWhiteSpace(
                request.ResolutionNotes) ||
            request.ResolutionNotes.Length > 1000)
        {
            return InvalidRequest(
                "Valid resolution notes are required.");
        }

        var actualCost = request.ActualCost.Value;

        var condition = request.ResultCondition.Value;

        var passedInspection =
            request.PassedInspection.Value;

        return await ExecuteTransitionAsync(
            id,
            MaintenanceStatus.InProgress,
            (maintenance, userId, now) =>
            {
                // Complete maintenance record

                maintenance.Status =
                    MaintenanceStatus.Completed;

                maintenance.ActualCost = actualCost;

                maintenance.ResultCondition = condition;

                maintenance.PassedInspection =
                    passedInspection;

                maintenance.ResolutionNotes =
                    request.ResolutionNotes.Trim();

                maintenance.ClosedAtUtc = now;

                maintenance.ClosedByUserId = userId;

                // Update asset condition

                maintenance.Asset.Condition = condition;

                // Restore rental availability only
                // after successful inspection

                maintenance.Asset.Status =
                    passedInspection
                        ? AssetStatus.Active
                        : AssetStatus.Damaged;

                maintenance.Asset.UpdatedAtUtc = now;
            },
            cancellationToken);
    }

    public async Task<MaintenanceResult> CancelAsync(
    Guid id,
    CancelMaintenanceDto request,
    CancellationToken cancellationToken = default)
    {
        // Validate cancellation reason

        if (string.IsNullOrWhiteSpace(request.Reason) ||
            request.Reason.Length > 1000)
        {
            return InvalidRequest(
                "A valid cancellation reason is required.");
        }

        return await ExecuteTransitionAsync(
            id,
            MaintenanceStatus.Open,
            (maintenance, userId, now) =>
            {
                // Cancel maintenance record

                maintenance.Status =
                    MaintenanceStatus.Cancelled;

                maintenance.ResolutionNotes =
                    request.Reason.Trim();

                maintenance.ClosedAtUtc = now;

                maintenance.ClosedByUserId = userId;

                // Restore previous asset status

                var previousStatus =
                    maintenance.PreviousAssetStatus;

                // Do not reactivate an asset in poor condition

                if (previousStatus == AssetStatus.Active &&
                    maintenance.Asset.Condition ==
                        AssetCondition.Poor)
                {
                    previousStatus =
                        AssetStatus.UnderMaintenance;
                }

                maintenance.Asset.Status = previousStatus;

                maintenance.Asset.UpdatedAtUtc = now;
            },
            cancellationToken);
    }
    private async Task<MaintenanceResult> ExecuteTransitionAsync(
    Guid id,
    MaintenanceStatus expectedStatus,
    Action<AssetMaintenance, Guid, DateTimeOffset> applyChanges,
    CancellationToken cancellationToken)
    {
        var organizationId = _currentTenant.OrganizationId;
        var userId = _currentTenant.UserId;

        // Validate tenant and employee

        if (organizationId == null || userId == null)
        {
            return new MaintenanceResult(
                MaintenanceOperationStatus.Unauthorized);
        }

        // Validate maintenance ID

        if (id == Guid.Empty)
        {
            return InvalidRequest(
                "Maintenance ID is required.");
        }

        try
        {
            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable,
                    cancellationToken);

            // Retrieve maintenance and asset

            var maintenance =
                await _context.MaintenanceRecords
                    .Include(x => x.Asset)
                    .FirstOrDefaultAsync(
                        x => x.Id == id &&
                             x.OrganizationId ==
                                organizationId.Value,
                        cancellationToken);

            if (maintenance == null)
            {
                return new MaintenanceResult(
                    MaintenanceOperationStatus.NotFound);
            }

            // Validate maintenance state

            if (maintenance.Status != expectedStatus ||
                maintenance.ClosedAtUtc != null)
            {
                return new MaintenanceResult(
                    MaintenanceOperationStatus.InvalidStatus,
                    Message:
                        $"Maintenance must have status {expectedStatus} to perform this operation.");
            }

            // Prevent inconsistent asset state

            if (maintenance.Asset.Status !=
                AssetStatus.UnderMaintenance)
            {
                return new MaintenanceResult(
                    MaintenanceOperationStatus.Conflict,
                    Message:
                        "Asset status was changed outside the maintenance workflow. Review the asset before continuing.");
            }

            // Ensure asset is not physically checked out

            var isCheckedOut =
                await _context.ReservationItems.AnyAsync(
                    x => x.OrganizationId ==
                            organizationId.Value &&
                         x.AssetId == maintenance.AssetId &&
                         x.CheckedOutAtUtc != null &&
                         x.ReturnedAtUtc == null,
                    cancellationToken);

            if (isCheckedOut)
            {
                return new MaintenanceResult(
                    MaintenanceOperationStatus.AssetUnavailable,
                    Message:
                        "The asset is currently checked out.");
            }

            var now = DateTimeOffset.UtcNow;

            // Execute requested lifecycle changes

            applyChanges(
                maintenance,
                userId.Value,
                now);

            maintenance.UpdatedAtUtc = now;

            // Save maintenance and asset together

            await _context.SaveChangesAsync(
                cancellationToken);

            var result = MapToDto(maintenance);

            await transaction.CommitAsync(
                cancellationToken);

            return new MaintenanceResult(
                MaintenanceOperationStatus.Success,
                result);
        }
        catch (DbUpdateConcurrencyException)
        {
            return MaintenanceConflict();
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException
            { Number: 2601 or 2627 or 1205 })
        {
            return MaintenanceConflict();
        }
        catch (SqlException ex)
            when (ex.Number is 2601 or 2627 or 1205)
        {
            return MaintenanceConflict();
        }
    }

    // GET MAINTENANCE HISTORY


    public async Task<PagedResult<MaintenanceListItemDto>> GetAllAsync(
        MaintenanceQueryDto query,
        CancellationToken cancellationToken = default)
    {
        var organizationId = _currentTenant.OrganizationId;

        // Pagination settings

        var page = Math.Max(query.Page, 1);

        var pageSize = Math.Clamp(
            query.PageSize, 1, 100);

        if (organizationId == null)
        {
            return new PagedResult<MaintenanceListItemDto>(
                Array.Empty<MaintenanceListItemDto>(),
                page,
                pageSize,
                0);
        }

        // Get current date in Nepal

        var today = ReservationRules.Today();

        // Tenant-specific maintenance query

        var maintenance = _context.MaintenanceRecords
            .AsNoTracking()
            .Where(x =>
                x.OrganizationId == organizationId.Value);

     
        // SEARCH
    

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();

            maintenance = maintenance.Where(x =>
                x.MaintenanceCode.Contains(search) ||
                x.Title.Contains(search) ||
                x.Asset.Name.Contains(search) ||
                x.Asset.AssetCode.Contains(search) ||
                (
                    x.VendorName != null &&
                    x.VendorName.Contains(search)
                ));
        }


        // FILTER BY ASSET


        if (query.AssetId.HasValue)
        {
            maintenance = maintenance.Where(x =>
                x.AssetId == query.AssetId.Value);
        }


        // FILTER BY STATUS


        if (query.Status.HasValue)
        {
            maintenance = maintenance.Where(x =>
                x.Status == query.Status.Value);
        }

        // FILTER BY TYPE


        if (query.Type.HasValue)
        {
            maintenance = maintenance.Where(x =>
                x.Type == query.Type.Value);
        }

        // FILTER OVERDUE MAINTENANCE


        if (query.OverdueOnly)
        {
            maintenance = maintenance.Where(x =>
                x.ClosedAtUtc == null &&
                x.ExpectedCompletionDate.HasValue &&
                x.ExpectedCompletionDate.Value < today);
        }

  
        // COUNT MATCHING RECORDS
   

        var totalCount = await maintenance.CountAsync(
            cancellationToken);

        var offset = (long)(page - 1) * pageSize;

        if (offset >= totalCount)
        {
            return new PagedResult<MaintenanceListItemDto>(
                Array.Empty<MaintenanceListItemDto>(),
                page,
                pageSize,
                totalCount);
        }

     
        // RETRIEVE PAGINATED RECORDS
    

        var items = await maintenance
            .OrderByDescending(x => x.CreatedAtUtc)
            .ThenBy(x => x.Id)
            .Skip((int)offset)
            .Take(pageSize)
            .Select(x => new MaintenanceListItemDto(
                x.Id,
                x.AssetId,
                x.Asset.AssetCode,
                x.Asset.Name,
                x.MaintenanceCode,
                x.Type,
                x.Status,
                x.Title,
                x.VendorName,
                x.ExpectedCompletionDate,
                x.Asset.Status,
                x.ActualCost,
                x.ResultCondition,
                x.PassedInspection,
                x.CreatedAtUtc,
                x.StartedAtUtc,
                x.ClosedAtUtc,

                x.ClosedAtUtc == null &&
                x.ExpectedCompletionDate.HasValue &&
                x.ExpectedCompletionDate.Value < today
            ))
            .ToListAsync(cancellationToken);

        return new PagedResult<MaintenanceListItemDto>(
            items,
            page,
            pageSize,
            totalCount);
    }

    // ==========================================
    // MAINTENANCE STATISTICS
    // ==========================================

    public async Task<MaintenanceStatsDto?> GetStatsAsync(
        MaintenanceStatsQueryDto query,
        CancellationToken cancellationToken = default)
    {
        var organizationId = _currentTenant.OrganizationId;

        if (organizationId == null)
        {
            return null;
        }

        // Nepal time zone

        const int nepalOffsetMinutes = 345;

        var nepalOffset =
            TimeSpan.FromMinutes(nepalOffsetMinutes);

        var year = query.Year ??
            DateTimeOffset.UtcNow.ToOffset(nepalOffset).Year;

        if (year < 2000 || year > 2100)
        {
            throw new ArgumentOutOfRangeException(
                nameof(query.Year));
        }

        var today = ReservationRules.Today();

        // Calculate annual date range

        var startDate = new DateTimeOffset(
            year,
            1,
            1,
            0,
            0,
            0,
            nepalOffset)
            .ToUniversalTime();

        var endDate = startDate.AddYears(1);

        // Consistent read transaction

        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        // Tenant-specific query

        var maintenance = _context.MaintenanceRecords
            .AsNoTracking()
            .Where(x =>
                x.OrganizationId == organizationId.Value);

        // CURRENT OPEN JOBS

        var openJobs = await maintenance.CountAsync(
            x => x.Status == MaintenanceStatus.Open,
            cancellationToken);

        // CURRENT IN-PROGRESS JOBS
       

        var inProgressJobs = await maintenance.CountAsync(
            x => x.Status ==
                MaintenanceStatus.InProgress,
            cancellationToken);

        // CURRENT OVERDUE JOBS

        var overdueJobs = await maintenance.CountAsync(
            x => x.ClosedAtUtc == null &&
                 x.ExpectedCompletionDate.HasValue &&
                 x.ExpectedCompletionDate.Value < today,
            cancellationToken);

        // COMPLETED JOBS FOR SELECTED YEAR

        var completed = maintenance.Where(x =>
            x.Status == MaintenanceStatus.Completed &&
            x.ClosedAtUtc.HasValue &&
            x.ClosedAtUtc.Value >= startDate &&
            x.ClosedAtUtc.Value < endDate);

        // CANCELLED JOBS FOR SELECTED YEAR

        var cancelledJobs = await maintenance.CountAsync(
            x => x.Status == MaintenanceStatus.Cancelled &&
                 x.ClosedAtUtc.HasValue &&
                 x.ClosedAtUtc.Value >= startDate &&
                 x.ClosedAtUtc.Value < endDate,
            cancellationToken);

        // MONTHLY MAINTENANCE EXPENSES

        var monthlyGroups = await completed
            .GroupBy(x =>
                x.ClosedAtUtc!.Value
                    .AddMinutes(nepalOffsetMinutes)
                    .Month)
            .Select(group => new
            {
                Month = group.Key,

                CompletedJobs = group.Count(),

                FailedInspections = group.Sum(x =>
                    x.PassedInspection == false ? 1 : 0),

                TotalCost = group.Sum(x =>
                    x.ActualCost ?? 0m)
            })
            .ToListAsync(cancellationToken);

        // Include all 12 months

        var monthlyExpenses = Enumerable.Range(1, 12)
            .Select(month =>
            {
                var data = monthlyGroups
                    .FirstOrDefault(x =>
                        x.Month == month);

                return new MonthlyMaintenanceExpenseDto(
                    month,

                    CultureInfo.InvariantCulture
                        .DateTimeFormat
                        .GetMonthName(month),

                    data?.CompletedJobs ?? 0,

                    data?.FailedInspections ?? 0,

                    data?.TotalCost ?? 0m
                );
            })
            .ToList();

        // ANNUAL MAINTENANCE TOTALS

        var completedJobs = monthlyExpenses.Sum(
            x => x.CompletedJobs);

        var failedInspections = monthlyExpenses.Sum(
            x => x.FailedInspections);

        var totalCost = monthlyExpenses.Sum(
            x => x.TotalCost);

        var averageCost = completedJobs == 0
            ? 0m
            : decimal.Round(
                totalCost / completedJobs,
                2,
                MidpointRounding.AwayFromZero);

        // MOST EXPENSIVE ASSETS TO MAINTAIN

        var expensiveAssets = await completed
            .GroupBy(x => new
            {
                x.AssetId,
                x.Asset.AssetCode,
                x.Asset.Name
            })
            .Select(group => new
            {
                group.Key.AssetId,

                group.Key.AssetCode,

                AssetName = group.Key.Name,

                CompletedJobs = group.Count(),

                TotalCost = group.Sum(x =>
                    x.ActualCost ?? 0m)
            })
            .Where(x => x.TotalCost > 0)
            .OrderByDescending(x => x.TotalCost)
            .ThenBy(x => x.AssetId)
            .Take(5)
            .ToListAsync(cancellationToken);

        var topAssets = expensiveAssets
            .Select(x => new AssetMaintenanceCostDto(
                x.AssetId,
                x.AssetCode,
                x.AssetName,
                x.CompletedJobs,
                x.TotalCost
            ))
            .ToList();

        await transaction.CommitAsync(
            cancellationToken);

       
        // RETURN STATISTICS

        return new MaintenanceStatsDto(
            year,
            "NPR",
            openJobs,
            inProgressJobs,
            overdueJobs,
            completedJobs,
            cancelledJobs,
            failedInspections,
            totalCost,
            averageCost,
            monthlyExpenses,
            topAssets
        );
    }
}