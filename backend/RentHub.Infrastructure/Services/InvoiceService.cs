using System;
using System.Collections.Generic;
using System.Text;
using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using RentHub.Application.DTOs.Invoices;
using RentHub.Application.Interfaces;
using RentHub.Domain.Entities;
using RentHub.Domain.Enums;
using RentHub.Infrastructure.Data;

namespace RentHub.Infrastructure.Services;

public class InvoiceService : IInvoiceService
{
    private readonly RentHubDbContext _context;
    private readonly ICurrentTenant _currentTenant;

    private const decimal MaxAmount =
        9999999999999999.99m;

    public InvoiceService(
        RentHubDbContext context,
        ICurrentTenant currentTenant)
    {
        _context = context;
        _currentTenant = currentTenant;
    }

    // GENERATE INVOICE

    public async Task<InvoiceResult> CreateAsync(
        CreateInvoiceDto request,
        CancellationToken cancellationToken = default)
    {
        var organizationId = _currentTenant.OrganizationId;
        var userId = _currentTenant.UserId;

        // Validate tenant and user

        if (organizationId == null || userId == null)
        {
            return new InvoiceResult(
                InvoiceOperationStatus.Unauthorized);
        }

        // Validate reservation ID

        if (request.ReservationId == Guid.Empty)
        {
            return InvalidRequest(
                "Reservation is required.");
        }

        // Validate damage fee

        if (request.DamageFee < 0 ||
            request.DamageFee > MaxAmount ||
            decimal.Round(request.DamageFee, 2) !=
                request.DamageFee)
        {
            return InvalidRequest(
                "Invalid damage fee.");
        }

        // Validate text length

        if (request.DamageFeeReason?.Length > 1000 ||
            request.Notes?.Length > 1000)
        {
            return InvalidRequest(
                "Reason or notes are too long.");
        }

        // Damage fee must have a reason

        if (request.DamageFee > 0 &&
            string.IsNullOrWhiteSpace(
                request.DamageFeeReason))
        {
            return InvalidRequest(
                "A reason is required for the damage fee.");
        }

        try
        {
            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable,
                    cancellationToken);

            // Retrieve reservation

            var reservation = await _context.Reservations
                .Include(x => x.Customer)
                .Include(x => x.Items)
                .FirstOrDefaultAsync(
                    x => x.Id == request.ReservationId &&
                         x.OrganizationId == organizationId.Value,
                    cancellationToken);

            if (reservation == null)
            {
                return new InvoiceResult(
                    InvoiceOperationStatus.ReservationNotFound);
            }

            // Only completed reservations can be invoiced

            if (reservation.Status !=
                ReservationStatus.Completed)
            {
                return new InvoiceResult(
                    InvoiceOperationStatus.InvalidReservationStatus,
                    Message:
                        "Only completed reservations can be invoiced.");
            }

            // Validate return information

            if (reservation.ReturnedAtUtc == null ||
                reservation.LateDays is null or < 0 ||
                reservation.Items.Count == 0 ||
                reservation.Items.Any(x =>
                    x.ReturnedAtUtc == null ||
                    x.DailyRate <= 0))
            {
                return InvalidRequest(
                    "Reservation contains invalid return information.");
            }

            // Prevent duplicate invoices

            var invoiceExists =
                await _context.Invoices.AnyAsync(
                    x => x.OrganizationId == organizationId.Value &&
                         x.ReservationId == reservation.Id,
                    cancellationToken);

            if (invoiceExists)
            {
                return new InvoiceResult(
                    InvoiceOperationStatus.AlreadyExists,
                    Message:
                        "An invoice already exists for this reservation.");
            }

            // Damage fee requires reported damage

            if (request.DamageFee > 0 &&
                !reservation.Items.Any(
                    x => x.DamageReported == true))
            {
                return InvalidRequest(
                    "No asset damage was reported for this reservation.");
            }

            // Calculate rental amount

            var rentalAmount =
                reservation.TotalRentalAmount;

            // Calculate late fee using price snapshots

            var totalDailyRate = reservation.Items.Sum(
                x => x.DailyRate);

            var lateDays = reservation.LateDays.Value;

            var lateFee = totalDailyRate * lateDays;

            // Calculate total invoice amount

            var totalAmount =
                rentalAmount +
                lateFee +
                request.DamageFee;

            if (rentalAmount < 0 ||
                lateFee < 0 ||
                totalAmount > MaxAmount)
            {
                return InvalidRequest(
                    "Invoice amount exceeds the supported limit.");
            }

            // Generate invoice number

            var invoiceId = Guid.NewGuid();

            var now = DateTimeOffset.UtcNow;

            // Create invoice

            var invoice = new Invoice
            {
                Id = invoiceId,

                OrganizationId = organizationId.Value,

                ReservationId = reservation.Id,

                InvoiceNumber =
                    $"INV-{invoiceId:N}".ToUpperInvariant(),

                RentalAmount = rentalAmount,

                LateFee = lateFee,

                DamageFee = request.DamageFee,

                TotalAmount = totalAmount,

                DamageFeeReason = request.DamageFee > 0
                    ? request.DamageFeeReason!.Trim()
                    : null,

                Notes = string.IsNullOrWhiteSpace(request.Notes)
                    ? null
                    : request.Notes.Trim(),

                IssuedAtUtc = now,

                IssuedByUserId = userId.Value,

                Reservation = reservation
            };

            // Save invoice

            _context.Invoices.Add(invoice);

            await _context.SaveChangesAsync(
                cancellationToken);

            var result = MapToDto(invoice);

            await transaction.CommitAsync(
                cancellationToken);

            return new InvoiceResult(
                InvoiceOperationStatus.Success,
                result);
        }
        catch (DbUpdateConcurrencyException)
        {
            return InvoiceConflict();
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException
            { Number: 2601 or 2627 or 1205 })
        {
            return InvoiceConflict();
        }
        catch (SqlException ex)
            when (ex.Number is 2601 or 2627 or 1205)
        {
            return InvoiceConflict();
        }
    }

    // GET INVOICE BY ID

    public async Task<InvoiceDto?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var organizationId = _currentTenant.OrganizationId;

        if (organizationId == null)
        {
            return null;
        }

        var invoice = await _context.Invoices
            .AsNoTracking()
            .Include(x => x.Reservation)
                .ThenInclude(x => x.Customer)
            .FirstOrDefaultAsync(
                x => x.Id == id &&
                     x.OrganizationId == organizationId.Value,
                cancellationToken);

        return invoice == null
            ? null
            : MapToDto(invoice);
    }

    // MAP INVOICE TO DTO

    private static InvoiceDto MapToDto(Invoice invoice)
    {
        return new InvoiceDto(
            invoice.Id,
            invoice.OrganizationId,
            invoice.ReservationId,
            invoice.Reservation.ReservationCode,
            invoice.Reservation.Customer.FullName,
            invoice.InvoiceNumber,
            invoice.RentalAmount,
            invoice.LateFee,
            invoice.DamageFee,
            invoice.TotalAmount,
            invoice.Reservation.TotalSecurityDeposit,
            invoice.DamageFeeReason,
            invoice.Notes,
            invoice.IssuedAtUtc,
            invoice.IssuedByUserId
        );
    }

    // INVALID REQUEST

    private static InvoiceResult InvalidRequest(
        string message)
    {
        return new InvoiceResult(
            InvoiceOperationStatus.InvalidRequest,
            Message: message);
    }

    // INVOICE CONFLICT

    private static InvoiceResult InvoiceConflict()
    {
        return new InvoiceResult(
            InvoiceOperationStatus.Conflict,
            Message:
                "Invoice generation conflict. Refresh and try again.");
    }
}