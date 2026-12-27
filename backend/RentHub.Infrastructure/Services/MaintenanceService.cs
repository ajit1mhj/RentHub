using System;
using System.Collections.Generic;
using System.Text;
using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using RentHub.Application.Common;
using RentHub.Application.DTOs.Maintenance;
using RentHub.Application.Interfaces;
using RentHub.Domain.Entities;
using RentHub.Domain.Enums;
using RentHub.Infrastructure.Data;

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
            maintenance.RowVersion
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
}