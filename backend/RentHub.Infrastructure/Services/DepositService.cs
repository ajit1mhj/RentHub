using System;
using System.Collections.Generic;
using System.Text;
using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using RentHub.Application.DTOs.Deposits;
using RentHub.Application.DTOs.Payments;
using RentHub.Application.Interfaces;
using RentHub.Domain.Entities;
using RentHub.Domain.Enums;
using RentHub.Infrastructure.Data;

namespace RentHub.Infrastructure.Services;

public class DepositService : IDepositService
{
    private readonly RentHubDbContext _context;
    private readonly ICurrentTenant _currentTenant;

    private const decimal MaxAmount =
        9999999999999999.99m;

    public DepositService(
        RentHubDbContext context,
        ICurrentTenant currentTenant)
    {
        _context = context;
        _currentTenant = currentTenant;
    }

    // COLLECT DEPOSIT

    public Task<PaymentResult> CollectAsync(
        Guid reservationId,
        DepositTransactionDto request,
        CancellationToken cancellationToken = default)
    {
        return ExecuteAsync(
            reservationId,
            request,
            PaymentKind.DepositReceived,
            cancellationToken);
    }

    // REFUND DEPOSIT

    public Task<PaymentResult> RefundAsync(
        Guid reservationId,
        DepositTransactionDto request,
        CancellationToken cancellationToken = default)
    {
        return ExecuteAsync(
            reservationId,
            request,
            PaymentKind.DepositRefund,
            cancellationToken);
    }

    // APPLY DEPOSIT TO INVOICE

    public Task<PaymentResult> ApplyAsync(
        Guid reservationId,
        DepositTransactionDto request,
        CancellationToken cancellationToken = default)
    {
        return ExecuteAsync(
            reservationId,
            request,
            PaymentKind.DepositAppliedToCharges,
            cancellationToken);
    }

    // PROCESS DEPOSIT TRANSACTION

    private async Task<PaymentResult> ExecuteAsync(
        Guid reservationId,
        DepositTransactionDto request,
        PaymentKind kind,
        CancellationToken cancellationToken)
    {
        var organizationId = _currentTenant.OrganizationId;
        var userId = _currentTenant.UserId;

        // Validate tenant and employee

        if (organizationId == null || userId == null)
        {
            return new PaymentResult(
                PaymentOperationStatus.Unauthorized);
        }

        // Validate identifiers

        if (reservationId == Guid.Empty ||
            request.RequestId == Guid.Empty)
        {
            return InvalidRequest(
                "Reservation ID and request ID are required.");
        }

        // Validate transaction amount

        if (request.Amount <= 0 ||
            request.Amount > MaxAmount ||
            decimal.Round(request.Amount, 2) != request.Amount)
        {
            return InvalidRequest(
                "Invalid transaction amount.");
        }

        // Validate optional fields

        if (request.ReferenceNumber?.Length > 100 ||
            request.Notes?.Length > 1000)
        {
            return InvalidRequest(
                "Reference number or notes are too long.");
        }

        var referenceNumber =
            string.IsNullOrWhiteSpace(request.ReferenceNumber)
                ? null
                : request.ReferenceNumber.Trim();

        var notes =
            string.IsNullOrWhiteSpace(request.Notes)
                ? null
                : request.Notes.Trim();

        // Validate payment method

        if (kind == PaymentKind.DepositAppliedToCharges)
        {
            if (request.Method.HasValue ||
                referenceNumber != null)
            {
                return InvalidRequest(
                    "Applying a deposit does not require a payment method or external reference.");
            }

            if (notes == null)
            {
                return InvalidRequest(
                    "A reason is required when applying a deposit.");
            }
        }
        else
        {
            if (!request.Method.HasValue ||
                !Enum.IsDefined(request.Method.Value))
            {
                return InvalidRequest(
                    "A valid payment method is required.");
            }

            if (request.Method.Value != PaymentMethod.Cash &&
                referenceNumber == null)
            {
                return InvalidRequest(
                    "A reference number is required for non-cash transactions.");
            }
        }

        try
        {
            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable,
                    cancellationToken);

            // Retrieve tenant reservation

            var reservation = await _context.Reservations
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x => x.Id == reservationId &&
                         x.OrganizationId == organizationId.Value,
                    cancellationToken);

            if (reservation == null)
            {
                return new PaymentResult(
                    PaymentOperationStatus.ReservationNotFound);
            }

            // Check idempotency before processing

            var existing = await _context.PaymentTransactions
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x => x.OrganizationId == organizationId.Value &&
                         x.RequestId == request.RequestId,
                    cancellationToken);

            if (existing != null)
            {
                if (existing.ReservationId == reservationId &&
                    existing.Kind == kind &&
                    existing.Amount == request.Amount &&
                    existing.Method == request.Method &&
                    existing.ReferenceNumber == referenceNumber &&
                    existing.Notes == notes)
                {
                    return new PaymentResult(
                        PaymentOperationStatus.AlreadyRecorded,
                        MapToDto(existing));
                }

                return new PaymentResult(
                    PaymentOperationStatus.Conflict,
                    Message:
                        "Request ID has already been used for another transaction.");
            }

            // Calculate current transaction totals

            var totals = await LoadTotalsAsync(
                organizationId.Value,
                reservationId,
                cancellationToken);

            switch (kind)
            {
                // COLLECT SECURITY DEPOSIT

                case PaymentKind.DepositReceived:
                    {
                        if (reservation.Status != ReservationStatus.Confirmed &&
                            reservation.Status != ReservationStatus.CheckedOut)
                        {
                            return InvalidStatus(
                                "Deposits can only be collected for confirmed or checked-out reservations.");
                        }

                        var remainingDeposit =
                            reservation.TotalSecurityDeposit -
                            totals.TotalReceived;

                        if (request.Amount > remainingDeposit)
                        {
                            return new PaymentResult(
                                PaymentOperationStatus.DepositLimitExceeded,
                                Message:
                                    $"Remaining deposit to collect is NPR {remainingDeposit:F2}.");
                        }

                        break;
                    }

                // REFUND SECURITY DEPOSIT

                case PaymentKind.DepositRefund:
                    {
                        if (reservation.Status != ReservationStatus.Completed &&
                            reservation.Status != ReservationStatus.Cancelled)
                        {
                            return InvalidStatus(
                                "Deposits can only be refunded after completion or cancellation.");
                        }

                        if (request.Amount > totals.DepositHeld)
                        {
                            return InsufficientDeposit(
                                totals.DepositHeld);
                        }

                        // Completed reservations require an invoice

                        if (reservation.Status ==
                            ReservationStatus.Completed)
                        {
                            var invoiceExists =
                                await _context.Invoices.AnyAsync(
                                    x => x.OrganizationId ==
                                            organizationId.Value &&
                                         x.ReservationId == reservationId,
                                    cancellationToken);

                            if (!invoiceExists)
                            {
                                return new PaymentResult(
                                    PaymentOperationStatus.InvoiceNotFound,
                                    Message:
                                        "Generate an invoice before refunding the deposit.");
                            }
                        }

                        break;
                    }

                // APPLY DEPOSIT TOWARD INVOICE

                case PaymentKind.DepositAppliedToCharges:
                    {
                        if (reservation.Status !=
                            ReservationStatus.Completed)
                        {
                            return InvalidStatus(
                                "Deposits can only be applied to completed reservations.");
                        }

                        if (request.Amount > totals.DepositHeld)
                        {
                            return InsufficientDeposit(
                                totals.DepositHeld);
                        }

                        var invoice = await _context.Invoices
                            .AsNoTracking()
                            .FirstOrDefaultAsync(
                                x => x.OrganizationId ==
                                        organizationId.Value &&
                                     x.ReservationId == reservationId,
                                cancellationToken);

                        if (invoice == null)
                        {
                            return new PaymentResult(
                                PaymentOperationStatus.InvoiceNotFound,
                                Message:
                                    "Generate an invoice before applying the deposit.");
                        }

                        // Calculate amount still owed

                        var outstandingBalance =
                            invoice.TotalAmount -
                            totals.RentalPaid -
                            totals.TotalApplied;

                        if (request.Amount > outstandingBalance)
                        {
                            return new PaymentResult(
                                PaymentOperationStatus.Overpayment,
                                Message:
                                    $"Outstanding invoice balance is NPR {outstandingBalance:F2}.");
                        }

                        break;
                    }

                default:
                    return InvalidRequest(
                        "Invalid deposit transaction type.");
            }

            // Create transaction record

            var payment = new PaymentTransaction
            {
                Id = Guid.NewGuid(),

                OrganizationId = organizationId.Value,

                ReservationId = reservationId,

                RequestId = request.RequestId,

                Kind = kind,

                Method = request.Method,

                Amount = request.Amount,

                ReferenceNumber = referenceNumber,

                Notes = notes,

                RecordedAtUtc = DateTimeOffset.UtcNow,

                RecordedByUserId = userId.Value
            };

            _context.PaymentTransactions.Add(payment);

            await _context.SaveChangesAsync(
                cancellationToken);

            var result = MapToDto(payment);

            await transaction.CommitAsync(
                cancellationToken);

            return new PaymentResult(
                PaymentOperationStatus.Success,
                result);
        }
        catch (DbUpdateConcurrencyException)
        {
            return TransactionConflict();
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException
            { Number: 2601 or 2627 or 1205 })
        {
            return TransactionConflict();
        }
        catch (SqlException ex)
            when (ex.Number is 2601 or 2627 or 1205)
        {
            return TransactionConflict();
        }
    }

    // GET DEPOSIT SUMMARY

    public async Task<DepositSummaryDto?> GetSummaryAsync(
        Guid reservationId,
        CancellationToken cancellationToken = default)
    {
        var organizationId = _currentTenant.OrganizationId;

        if (organizationId == null)
        {
            return null;
        }

        var reservation = await _context.Reservations
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.Id == reservationId &&
                     x.OrganizationId == organizationId.Value,
                cancellationToken);

        if (reservation == null)
        {
            return null;
        }

        var totals = await LoadTotalsAsync(
            organizationId.Value,
            reservationId,
            cancellationToken);

        return new DepositSummaryDto(
            reservation.Id,
            reservation.TotalSecurityDeposit,
            totals.TotalReceived,
            totals.TotalRefunded,
            totals.TotalApplied,
            totals.DepositHeld
        );
    }

    // LOAD TRANSACTION TOTALS

    private async Task<LedgerTotals> LoadTotalsAsync(
        Guid organizationId,
        Guid reservationId,
        CancellationToken cancellationToken)
    {
        var totals = await _context.PaymentTransactions
            .AsNoTracking()
            .Where(x =>
                x.OrganizationId == organizationId &&
                x.ReservationId == reservationId)
            .GroupBy(x => x.Kind)
            .Select(group => new
            {
                Kind = group.Key,
                Amount = group.Sum(x => x.Amount)
            })
            .ToListAsync(cancellationToken);

        decimal GetTotal(PaymentKind kind)
        {
            return totals
                .FirstOrDefault(x => x.Kind == kind)
                ?.Amount ?? 0m;
        }

        return new LedgerTotals(
            GetTotal(PaymentKind.RentalPayment),
            GetTotal(PaymentKind.DepositReceived),
            GetTotal(PaymentKind.DepositRefund),
            GetTotal(PaymentKind.DepositAppliedToCharges)
        );
    }

    // INTERNAL BALANCE MODEL

    private record LedgerTotals(
        decimal RentalPaid,
        decimal TotalReceived,
        decimal TotalRefunded,
        decimal TotalApplied)
    {
        public decimal DepositHeld =>
            TotalReceived -
            TotalRefunded -
            TotalApplied;
    }

    // MAP PAYMENT TO DTO

    private static PaymentDto MapToDto(
        PaymentTransaction payment)
    {
        return new PaymentDto(
            payment.Id,
            payment.OrganizationId,
            payment.ReservationId,
            payment.RequestId,
            payment.Kind,
            payment.Method,
            payment.Amount,
            payment.ReferenceNumber,
            payment.Notes,
            payment.RecordedAtUtc,
            payment.RecordedByUserId
        );
    }

    private static PaymentResult InvalidRequest(
        string message)
    {
        return new PaymentResult(
            PaymentOperationStatus.InvalidRequest,
            Message: message);
    }

    private static PaymentResult InvalidStatus(
        string message)
    {
        return new PaymentResult(
            PaymentOperationStatus.InvalidReservationStatus,
            Message: message);
    }

    private static PaymentResult InsufficientDeposit(
        decimal depositHeld)
    {
        return new PaymentResult(
            PaymentOperationStatus.InsufficientDeposit,
            Message:
                $"Available deposit balance is NPR {depositHeld:F2}.");
    }

    private static PaymentResult TransactionConflict()
    {
        return new PaymentResult(
            PaymentOperationStatus.Conflict,
            Message:
                "Deposit transaction conflict. Retry using the same request ID.");
    }
}