using System;
using System.Collections.Generic;
using System.Text;
using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using RentHub.Application.Common;
using RentHub.Application.DTOs.Reservations;
using RentHub.Application.Interfaces;
using RentHub.Domain.Entities;
using RentHub.Domain.Enums;
using RentHub.Infrastructure.Data;

namespace RentHub.Infrastructure.Services;

public class ReservationService : IReservationService
{
    private readonly RentHubDbContext _context;
    private readonly ICurrentTenant _currentTenant;

    public ReservationService(
        RentHubDbContext context,
        ICurrentTenant currentTenant)
    {
        _context = context;
        _currentTenant = currentTenant;
    }

    private Guid GetOrganizationId()
    {
        return _currentTenant.OrganizationId
            ?? throw new UnauthorizedAccessException(
                "Organization context is missing.");
    }

    // CREATE RESERVATION

    public async Task<ReservationResult> CreateAsync(
        CreateReservationDto request,
        CancellationToken cancellationToken = default)
    {
        var organizationId = GetOrganizationId();

        // Validate date range

        var error = ReservationRules.ValidateDateRange(
            request.StartDate,
            request.EndDate);

        if (error != null)
        {
            return InvalidRequest(error);
        }

        // Validate customer ID

        if (request.CustomerId == Guid.Empty)
        {
            return InvalidRequest("Customer is required.");
        }

        // Validate asset IDs

        if (request.AssetIds == null ||
            request.AssetIds.Length == 0 ||
            request.AssetIds.Length >
                ReservationRules.MaxAssetsPerReservation)
        {
            return InvalidRequest(
                "Invalid number of assets.");
        }

        if (request.AssetIds.Any(x => x == Guid.Empty) ||
            request.AssetIds.Distinct().Count() !=
                request.AssetIds.Length)
        {
            return InvalidRequest(
                "Invalid or duplicate asset IDs.");
        }

        if (request.Notes?.Length > 1000)
        {
            return InvalidRequest("Notes are too long.");
        }

        var startDate = request.StartDate!.Value;
        var endDate = request.EndDate!.Value;

        var rentalDays =
            endDate.DayNumber - startDate.DayNumber;

        var assetIds = request.AssetIds;

        try
        {
            // Start transaction

            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable,
                    cancellationToken);

            // Find customer

            var customer = await _context.Customers
                .FirstOrDefaultAsync(
                    x => x.Id == request.CustomerId &&
                         x.OrganizationId == organizationId,
                    cancellationToken);

            if (customer == null)
            {
                return new ReservationResult(
                    ReservationOperationStatus.CustomerNotFound);
            }

            if (!customer.IsActive)
            {
                return new ReservationResult(
                    ReservationOperationStatus.InactiveCustomer);
            }

            // Retrieve selected assets

            var assets = await _context.Assets
                .Where(x =>
                    x.OrganizationId == organizationId &&
                    assetIds.Contains(x.Id))
                .OrderBy(x => x.Id)
                .ToListAsync(cancellationToken);

            if (assets.Count != assetIds.Length)
            {
                return new ReservationResult(
                    ReservationOperationStatus.AssetNotFound);
            }

            // Check asset status

            if (assets.Any(x =>
                x.Status != AssetStatus.Active))
            {
                return new ReservationResult(
                    ReservationOperationStatus.AssetUnavailable,
                    Message: "One or more assets are inactive.");
            }
            // Check for active maintenance jobs

            var hasActiveMaintenance =
                await _context.MaintenanceRecords.AnyAsync(
                    x => x.OrganizationId == organizationId &&
                         assetIds.Contains(x.AssetId) &&
                         x.ClosedAtUtc == null,
                    cancellationToken);

            if (hasActiveMaintenance)
            {
                return new ReservationResult(
                    ReservationOperationStatus.AssetUnavailable,
                    Message:
                        "One or more assets are under maintenance.");
            }

            // Check for overlapping daily allocations

            var hasConflict =
                await _context.ReservationAssetDays.AnyAsync(
                    x => x.OrganizationId == organizationId &&
                         assetIds.Contains(x.AssetId) &&
                         x.RentalDate >= startDate &&
                         x.RentalDate < endDate,
                    cancellationToken);

            if (hasConflict)
            {
                return new ReservationResult(
                    ReservationOperationStatus.AssetUnavailable,
                    Message: "One or more assets are already reserved.");
            }

            // Check for overdue assets

            var today = ReservationRules.Today();

            var hasOverdueAssets =
                await _context.ReservationItems.AnyAsync(
                    x => x.OrganizationId == organizationId &&
                         assetIds.Contains(x.AssetId) &&
                         x.Reservation.Status ==
                             ReservationStatus.CheckedOut &&
                         x.Reservation.EndDate <= today,
                    cancellationToken);

            if (hasOverdueAssets)
            {
                return new ReservationResult(
                    ReservationOperationStatus.AssetUnavailable,
                    Message: "One or more assets have not been returned.");
            }

            // Validate stored pricing

            if (assets.Any(x =>
                x.DailyRate <= 0 ||
                x.SecurityDeposit < 0))
            {
                return InvalidRequest(
                    "One or more assets have invalid pricing.");
            }

            // Calculate rental amount

            var totalRentalAmount = assets.Sum(
                x => x.DailyRate * rentalDays);

            // Calculate deposit

            var totalSecurityDeposit = assets.Sum(
                x => x.SecurityDeposit);

            const decimal maxAmount = 9999999999999999.99m;

            if (totalRentalAmount > maxAmount ||
                totalSecurityDeposit > maxAmount)
            {
                return InvalidRequest(
                    "Reservation amount exceeds the supported limit.");
            }

            // Create reservation

            var reservationId = Guid.NewGuid();

            var reservation = new Reservation
            {
                Id = reservationId,
                OrganizationId = organizationId,
                CustomerId = customer.Id,

                ReservationCode =
                    $"RES-{reservationId:N}".ToUpperInvariant(),

                StartDate = startDate,
                EndDate = endDate,

                Status = ReservationStatus.Confirmed,

                TotalRentalAmount = totalRentalAmount,
                TotalSecurityDeposit = totalSecurityDeposit,

                Notes = string.IsNullOrWhiteSpace(request.Notes)
                    ? null
                    : request.Notes.Trim(),

                Customer = customer
            };

            // Create reservation items

            foreach (var asset in assets)
            {
                var item = new ReservationItem
                {
                    Id = Guid.NewGuid(),
                    OrganizationId = organizationId,
                    ReservationId = reservation.Id,
                    AssetId = asset.Id,

                    // Snapshot current asset prices
                    DailyRate = asset.DailyRate,
                    SecurityDeposit = asset.SecurityDeposit,

                    Asset = asset,
                    Reservation = reservation
                };

                // Generate reserved calendar days

                for (var i = 0; i < rentalDays; i++)
                {
                    item.ReservedDays.Add(
                        new ReservationAssetDay
                        {
                            OrganizationId = organizationId,
                            ReservationId = reservation.Id,
                            AssetId = asset.Id,
                            RentalDate = startDate.AddDays(i)
                        });
                }

                reservation.Items.Add(item);
            }

            // Save the complete reservation

            _context.Reservations.Add(reservation);

            await _context.SaveChangesAsync(
                cancellationToken);

            var result = MapToDto(reservation);

            await transaction.CommitAsync(
                cancellationToken);

            return new ReservationResult(
                ReservationOperationStatus.Success,
                result);
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException
            { Number: 2601 or 2627 or 1205 })
        {
            return BookingConflict();
        }
        catch (SqlException ex)
            when (ex.Number is 2601 or 2627 or 1205)
        {
            return BookingConflict();
        }
    }

    // GET RESERVATION BY ID

    public async Task<ReservationDto?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var organizationId = GetOrganizationId();

        var reservation = await _context.Reservations
            .AsNoTracking()
            .Include(x => x.Customer)
            .Include(x => x.Items)
                .ThenInclude(x => x.Asset)
            .FirstOrDefaultAsync(
                x => x.Id == id &&
                     x.OrganizationId == organizationId,
                cancellationToken);

        return reservation == null
            ? null
            : MapToDto(reservation);
    }

    // MAP RESERVATION TO DTO

   

    private static ReservationResult InvalidRequest(
        string message)
    {
        return new ReservationResult(
            ReservationOperationStatus.InvalidRequest,
            Message: message);
    }

    private static ReservationResult BookingConflict()
    {
        return new ReservationResult(
            ReservationOperationStatus.Conflict,
            Message: "Booking conflict. Refresh availability and try again.");
    }
    private IQueryable<Reservation> TenantReservations()
    {
        var organizationId = GetOrganizationId();

        return _context.Reservations.Where(
            x => x.OrganizationId == organizationId);
    }
    public async Task<PagedResult<ReservationListItemDto>> GetAllAsync(
    ReservationQueryDto query,
    CancellationToken cancellationToken = default)
    {
        var reservations = TenantReservations()
            .AsNoTracking();

        // Search

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();

            reservations = reservations.Where(x =>
                x.ReservationCode.Contains(search) ||
                x.Customer.FullName.Contains(search) ||
                x.Customer.CustomerCode.Contains(search));
        }

        // Filter by customer

        if (query.CustomerId.HasValue)
        {
            reservations = reservations.Where(x =>
                x.CustomerId == query.CustomerId.Value);
        }

        // Filter by status

        if (query.Status.HasValue)
        {
            reservations = reservations.Where(x =>
                x.Status == query.Status.Value);
        }

        // Filter reservations overlapping the requested dates

        if (query.FromDate.HasValue)
        {
            reservations = reservations.Where(x =>
                x.EndDate > query.FromDate.Value);
        }

        if (query.ToDate.HasValue)
        {
            reservations = reservations.Where(x =>
                x.StartDate < query.ToDate.Value);
        }

        // Pagination

        var page = Math.Max(query.Page, 1);

        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var totalCount = await reservations.CountAsync(
            cancellationToken);

        var offset = (long)(page - 1) * pageSize;

        if (offset >= totalCount)
        {
            return new PagedResult<ReservationListItemDto>(
                Array.Empty<ReservationListItemDto>(),
                page,
                pageSize,
                totalCount);
        }

        var items = await reservations
            .OrderByDescending(x => x.CreatedAtUtc)
            .ThenBy(x => x.Id)
            .Skip((int)offset)
            .Take(pageSize)
            .Select(x => new ReservationListItemDto(
                x.Id,
                x.CustomerId,
                x.Customer.FullName,
                x.ReservationCode,
                x.StartDate,
                x.EndDate,
                x.Status,
                x.Items.Count,
                x.TotalRentalAmount,
                x.TotalSecurityDeposit,
                x.CreatedAtUtc
            ))
            .ToListAsync(cancellationToken);

        return new PagedResult<ReservationListItemDto>(
            items,
            page,
            pageSize,
            totalCount);
    }
    public async Task<ReservationResult> CancelAsync(
    Guid id,
    CancellationToken cancellationToken = default)
    {
        var organizationId = GetOrganizationId();

        try
        {
            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable,
                    cancellationToken);

            // Retrieve reservation

            var reservation = await TenantReservations()
                .Include(x => x.Customer)
                .Include(x => x.Items)
                    .ThenInclude(x => x.Asset)
                .FirstOrDefaultAsync(
                    x => x.Id == id,
                    cancellationToken);

            if (reservation == null)
            {
                return new ReservationResult(
                    ReservationOperationStatus.NotFound);
            }

            // Already cancelled

            if (reservation.Status ==
                ReservationStatus.Cancelled)
            {
                return new ReservationResult(
                    ReservationOperationStatus.Success,
                    MapToDto(reservation));
            }

            // Only confirmed reservations can be cancelled

            if (reservation.Status !=
                ReservationStatus.Confirmed)
            {
                return new ReservationResult(
                    ReservationOperationStatus.InvalidStatus,
                    Message:
                        "Only confirmed reservations can be cancelled.");
            }

            // Find all allocated dates

            var reservedDays =
                await _context.ReservationAssetDays
                    .Where(x =>
                        x.OrganizationId == organizationId &&
                        x.ReservationId == reservation.Id)
                    .ToListAsync(cancellationToken);

            // Release allocated dates

            _context.ReservationAssetDays.RemoveRange(
                reservedDays);

            // Update reservation status

            reservation.Status =
                ReservationStatus.Cancelled;

            reservation.UpdatedAtUtc =
                DateTimeOffset.UtcNow;

            // Save all changes

            await _context.SaveChangesAsync(
                cancellationToken);

            var result = MapToDto(reservation);

            await transaction.CommitAsync(
                cancellationToken);

            return new ReservationResult(
                ReservationOperationStatus.Success,
                result);
        }
        catch (DbUpdateConcurrencyException)
        {
            return CancellationConflict();
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException
            { Number: 1205 })
        {
            return CancellationConflict();
        }
        catch (SqlException ex)
            when (ex.Number == 1205)
        {
            return CancellationConflict();
        }
    }
    private static ReservationResult CancellationConflict()
    {
        return new ReservationResult(
            ReservationOperationStatus.Conflict,
            Message:
                "The reservation changed during cancellation. Refresh and try again.");
    }
    public async Task<ReservationStatsDto> GetStatsAsync(
    CancellationToken cancellationToken = default)
    {
        var today = ReservationRules.Today();

        var stats = await TenantReservations()
            .AsNoTracking()
            .GroupBy(x => 1)
            .Select(g => new ReservationStatsDto(
                g.Count(),

                g.Count(x =>
                    x.Status == ReservationStatus.Confirmed),

                g.Count(x =>
                    x.Status == ReservationStatus.CheckedOut),

                g.Count(x =>
                    x.Status == ReservationStatus.Completed),

                g.Count(x =>
                    x.Status == ReservationStatus.Cancelled),

                g.Count(x =>
                    x.Status == ReservationStatus.CheckedOut &&
                    x.EndDate <= today)
            ))
            .SingleOrDefaultAsync(cancellationToken);

        return stats ?? new ReservationStatsDto(
            0, 0, 0, 0, 0, 0);
    }
    public async Task<ReservationResult> CheckoutAsync(
    Guid id,
    CheckoutReservationDto request,
    CancellationToken cancellationToken = default)
    {

        var organizationId = GetOrganizationId();

        var userId = _currentTenant.UserId
            ?? throw new UnauthorizedAccessException(
                "User context is missing.");

        // Validate checkout request

        if (request.Items == null ||
            request.Items.Length == 0 ||
            request.Items.Length >
                ReservationRules.MaxAssetsPerReservation)
        {
            return InvalidRequest("Invalid number of assets.");
        }

        if (request.Items.Any(x =>
            x == null ||
            x.AssetId == Guid.Empty ||
            !x.Condition.HasValue ||
            x.Condition.Value == AssetCondition.Unknown ||
            !Enum.IsDefined(x.Condition.Value) ||
            x.Notes?.Length > 1000))
        {
            return InvalidRequest(
                "Invalid asset details or condition.");
        }

        if (request.Items.Select(x => x.AssetId)
            .Distinct().Count() != request.Items.Length)
        {
            return InvalidRequest(
                "Duplicate assets are not allowed.");
        }

        if (request.Notes?.Length > 1000)
        {
            return InvalidRequest("Notes are too long.");
        }

        try
        {
            // Begin transaction

            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable,
                    cancellationToken);

            // Retrieve reservation

            var reservation = await TenantReservations()
                .Include(x => x.Customer)
                .Include(x => x.Items)
                    .ThenInclude(x => x.Asset)
                .FirstOrDefaultAsync(
                    x => x.Id == id,
                    cancellationToken);

            if (reservation == null)
            {
                return new ReservationResult(
                    ReservationOperationStatus.NotFound);
            }
            // Check for active maintenance

            var maintenanceAssetIds = reservation.Items
                .Select(x => x.AssetId)
                .ToArray();

            var hasActiveMaintenance =
                await _context.MaintenanceRecords.AnyAsync(
                    x => x.OrganizationId == organizationId &&
                         maintenanceAssetIds.Contains(x.AssetId) &&
                         x.ClosedAtUtc == null,
                    cancellationToken);

            if (hasActiveMaintenance)
            {
                return new ReservationResult(
                    ReservationOperationStatus.AssetUnavailable,
                    Message:
                        "Checkout failed because one or more assets are under maintenance.");
            }
            // Check reservation status

            if (reservation.Status !=
                ReservationStatus.Confirmed)
            {
                return new ReservationResult(
                    ReservationOperationStatus.InvalidStatus,
                    Message:
                        "Only confirmed reservations can be checked out.");
            }

            // Validate checkout date

            var today = ReservationRules.Today();

            if (today < reservation.StartDate ||
                today >= reservation.EndDate)
            {
                return new ReservationResult(
                    ReservationOperationStatus.InvalidStatus,
                    Message:
                        "Checkout must occur within the reserved rental period.");
            }

            // Validate customer

            if (!reservation.Customer.IsActive)
            {
                return new ReservationResult(
                    ReservationOperationStatus.InactiveCustomer,
                    Message: "Customer is inactive.");
            }

            // Match request items against reservation items

            var checkoutItems = request.Items
                .ToDictionary(x => x.AssetId);

            if (reservation.Items.Count == 0 ||
                reservation.Items.Count != checkoutItems.Count ||
                reservation.Items.Any(x =>
                    !checkoutItems.ContainsKey(x.AssetId)))
            {
                return InvalidRequest(
                    "Checkout must include all reserved assets.");
            }

            // Validate current item state

            if (reservation.Items.Any(x =>
                x.CheckedOutAtUtc.HasValue ||
                x.ReturnedAtUtc.HasValue))
            {
                return new ReservationResult(
                    ReservationOperationStatus.Conflict,
                    Message: "Invalid reservation item state.");
            }

            // Validate operational asset status

            if (reservation.Items.Any(x =>
                x.Asset.Status != AssetStatus.Active))
            {
                return new ReservationResult(
                    ReservationOperationStatus.AssetUnavailable,
                    Message:
                        "One or more assets are not operational.");
            }

            var assetIds = reservation.Items
                .Select(x => x.AssetId)
                .ToArray();

            // Verify today's daily allocations

            var allocatedToday =
                await _context.ReservationAssetDays.CountAsync(
                    x => x.OrganizationId == organizationId &&
                         x.ReservationId == reservation.Id &&
                         x.RentalDate == today &&
                         assetIds.Contains(x.AssetId),
                    cancellationToken);

            if (allocatedToday != assetIds.Length)
            {
                return new ReservationResult(
                    ReservationOperationStatus.Conflict,
                    Message: "Reservation allocations are incomplete.");
            }

            // Check physical asset availability

            var hasActiveCheckout =
                await _context.ReservationItems.AnyAsync(
                    x => x.OrganizationId == organizationId &&
                         x.ReservationId != reservation.Id &&
                         assetIds.Contains(x.AssetId) &&
                         x.CheckedOutAtUtc != null &&
                         x.ReturnedAtUtc == null,
                    cancellationToken);

            if (hasActiveCheckout)
            {
                return new ReservationResult(
                    ReservationOperationStatus.AssetUnavailable,
                    Message:
                        "One or more assets have not been returned by another customer.");
            }

            // Record checkout information

            var now = DateTimeOffset.UtcNow;

            foreach (var item in reservation.Items)
            {
                var checkoutItem =
                    checkoutItems[item.AssetId];

                item.CheckoutCondition =
                    checkoutItem.Condition!.Value;

                item.CheckoutNotes =
                    string.IsNullOrWhiteSpace(checkoutItem.Notes)
                        ? null
                        : checkoutItem.Notes.Trim();

                item.CheckedOutAtUtc = now;

                item.UpdatedAtUtc = now;
            }

            // Update reservation

            reservation.Status =
                ReservationStatus.CheckedOut;

            reservation.CheckedOutAtUtc = now;

            reservation.CheckedOutByUserId = userId;

            reservation.CheckoutNotes =
                string.IsNullOrWhiteSpace(request.Notes)
                    ? null
                    : request.Notes.Trim();

            reservation.UpdatedAtUtc = now;

            // Save database changes

            await _context.SaveChangesAsync(
                cancellationToken);

            var result = MapToDto(reservation);

            await transaction.CommitAsync(
                cancellationToken);

            return new ReservationResult(
                ReservationOperationStatus.Success,
                result);
        }
        catch (DbUpdateConcurrencyException)
        {
            return CheckoutConflict();
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException
            { Number: 2601 or 2627 or 1205 })
        {
            return CheckoutConflict();
        }
        catch (SqlException ex)
            when (ex.Number is 2601 or 2627 or 1205)
        {
            return CheckoutConflict();
        }
    }
    private static ReservationResult CheckoutConflict()
    {
        return new ReservationResult(
            ReservationOperationStatus.Conflict,
            Message:
                "Checkout conflict. Refresh the reservation and try again.");
    }
    private static ReservationDto MapToDto(
    Reservation reservation)
    {
        var rentalDays =
            reservation.EndDate.DayNumber -
            reservation.StartDate.DayNumber;

        var items = reservation.Items
            .Select(x => new ReservationItemDto(
                x.Id,
                x.AssetId,
                x.Asset.AssetCode,
                x.Asset.Name,
                x.DailyRate,
                x.SecurityDeposit,
                x.DailyRate * rentalDays,
                x.CheckoutCondition,
                x.CheckoutNotes,
                x.CheckedOutAtUtc,
                x.ReturnedAtUtc,
                x.ReturnCondition,
                x.ReturnNotes,
                x.DamageReported,
                x.DamageDescription
            ))
            .ToList();

        return new ReservationDto(
            reservation.Id,
            reservation.OrganizationId,
            reservation.CustomerId,
            reservation.Customer.FullName,
            reservation.ReservationCode,
            reservation.StartDate,
            reservation.EndDate,
            rentalDays,
            reservation.Status,
            reservation.TotalRentalAmount,
            reservation.TotalSecurityDeposit,
            reservation.Notes,
            items,
            reservation.CreatedAtUtc,
            reservation.CheckedOutAtUtc,
            reservation.CheckedOutByUserId,
            reservation.CheckoutNotes,
            reservation.ReturnedAtUtc,
            reservation.ReturnedByUserId,
            reservation.ReturnNotes,
            reservation.LateDays
        );
    }
    public async Task<ReservationResult> ReturnAsync(
    Guid id,
    ReturnReservationDto request,
    CancellationToken cancellationToken = default)
    {
        var organizationId = GetOrganizationId();

        var userId = _currentTenant.UserId
            ?? throw new UnauthorizedAccessException(
                "User context is missing.");

        // Validate request

        if (request.Items == null ||
            request.Items.Length == 0 ||
            request.Items.Length >
                ReservationRules.MaxAssetsPerReservation)
        {
            return InvalidRequest("Invalid number of assets.");
        }

        if (request.Items.Any(x =>
            x == null ||
            x.AssetId == Guid.Empty ||
            !x.Condition.HasValue ||
            x.Condition.Value == AssetCondition.Unknown ||
            !Enum.IsDefined(x.Condition.Value) ||
            !x.DamageReported.HasValue ||
            x.Notes?.Length > 1000 ||
            x.DamageDescription?.Length > 1000))
        {
            return InvalidRequest("Invalid return details.");
        }

        if (request.Items.Select(x => x.AssetId)
            .Distinct().Count() != request.Items.Length)
        {
            return InvalidRequest(
                "Duplicate assets are not allowed.");
        }

        if (request.Notes?.Length > 1000)
        {
            return InvalidRequest("Notes are too long.");
        }

        foreach (var item in request.Items)
        {
            if (item.DamageReported == true &&
                string.IsNullOrWhiteSpace(item.DamageDescription))
            {
                return InvalidRequest(
                    "Damage description is required.");
            }

            if (item.DamageReported == false &&
                !string.IsNullOrWhiteSpace(item.DamageDescription))
            {
                return InvalidRequest(
                    "Damage description requires reported damage.");
            }
        }

        try
        {
            // Begin transaction

            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable,
                    cancellationToken);

            // Retrieve reservation

            var reservation = await TenantReservations()
                .Include(x => x.Customer)
                .Include(x => x.Items)
                    .ThenInclude(x => x.Asset)
                .FirstOrDefaultAsync(
                    x => x.Id == id,
                    cancellationToken);

            if (reservation == null)
            {
                return new ReservationResult(
                    ReservationOperationStatus.NotFound);
            }

            // Validate reservation status

            if (reservation.Status !=
                ReservationStatus.CheckedOut)
            {
                return new ReservationResult(
                    ReservationOperationStatus.InvalidStatus,
                    Message:
                        "Only checked-out reservations can be returned.");
            }

            // Match all returned assets

            var returnItems = request.Items
                .ToDictionary(x => x.AssetId);

            if (reservation.Items.Count == 0 ||
                reservation.Items.Count != returnItems.Count ||
                reservation.Items.Any(x =>
                    !returnItems.ContainsKey(x.AssetId)))
            {
                return InvalidRequest(
                    "Return must include all reserved assets.");
            }

            // Validate checkout state

            if (!reservation.CheckedOutAtUtc.HasValue ||
                reservation.Items.Any(x =>
                    !x.CheckedOutAtUtc.HasValue ||
                    !x.CheckoutCondition.HasValue ||
                    x.ReturnedAtUtc.HasValue))
            {
                return new ReservationResult(
                    ReservationOperationStatus.Conflict,
                    Message: "Invalid checkout state.");
            }

            var now = DateTimeOffset.UtcNow;
            var today = ReservationRules.Today();

            if (now < reservation.CheckedOutAtUtc.Value ||
                reservation.Items.Any(x =>
                    now < x.CheckedOutAtUtc!.Value))
            {
                return new ReservationResult(
                    ReservationOperationStatus.Conflict,
                    Message: "Invalid return timestamp.");
            }

            // Calculate late days

            var lateDays = Math.Max(
                0,
                today.DayNumber -
                reservation.EndDate.DayNumber);

            // Process each returned asset

            foreach (var item in reservation.Items)
            {
                var returnItem = returnItems[item.AssetId];

                item.ReturnCondition =
                    returnItem.Condition!.Value;

                item.DamageReported =
                    returnItem.DamageReported!.Value;

                item.DamageDescription =
                    item.DamageReported == true
                        ? returnItem.DamageDescription!.Trim()
                        : null;

                item.ReturnNotes =
                    string.IsNullOrWhiteSpace(returnItem.Notes)
                        ? null
                        : returnItem.Notes.Trim();

                item.ReturnedAtUtc = now;
                item.UpdatedAtUtc = now;

                // Update actual asset condition

                item.Asset.Condition =
                    returnItem.Condition.Value;

                // Mark damaged assets as unavailable

                if (item.DamageReported == true &&
                    item.Asset.Status != AssetStatus.Retired)
                {
                    item.Asset.Status = AssetStatus.Damaged;
                }
                else if (
                    returnItem.Condition == AssetCondition.Poor &&
                    item.Asset.Status == AssetStatus.Active)
                {
                    item.Asset.Status =
                        AssetStatus.UnderMaintenance;
                }

                item.Asset.UpdatedAtUtc = now;
            }

            // Release future unused reserved days

            var unusedDays =
                await _context.ReservationAssetDays
                    .Where(x =>
                        x.OrganizationId == organizationId &&
                        x.ReservationId == reservation.Id &&
                        x.RentalDate > today)
                    .ToListAsync(cancellationToken);

            _context.ReservationAssetDays.RemoveRange(
                unusedDays);

            // Complete reservation

            reservation.Status =
                ReservationStatus.Completed;

            reservation.ReturnedAtUtc = now;

            reservation.ReturnedByUserId = userId;

            reservation.LateDays = lateDays;

            reservation.ReturnNotes =
                string.IsNullOrWhiteSpace(request.Notes)
                    ? null
                    : request.Notes.Trim();

            reservation.UpdatedAtUtc = now;

            // Save everything

            await _context.SaveChangesAsync(
                cancellationToken);

            var result = MapToDto(reservation);

            await transaction.CommitAsync(
                cancellationToken);

            return new ReservationResult(
                ReservationOperationStatus.Success,
                result);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ReturnConflict();
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException
            { Number: 1205 })
        {
            return ReturnConflict();
        }
        catch (SqlException ex)
            when (ex.Number == 1205)
        {
            return ReturnConflict();
        }
    }
    private static ReservationResult ReturnConflict()
    {
        return new ReservationResult(
            ReservationOperationStatus.Conflict,
            Message:
                "Return conflict. Refresh the reservation and try again.");
    }
}