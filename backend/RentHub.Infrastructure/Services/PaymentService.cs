using System;
using System.Collections.Generic;
using System.Text;
using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using RentHub.Application.DTOs.Payments;
using RentHub.Application.Interfaces;
using RentHub.Domain.Entities;
using RentHub.Domain.Enums;
using RentHub.Infrastructure.Data;

namespace RentHub.Infrastructure.Services;

public class PaymentService : IPaymentService
{
    private readonly RentHubDbContext _context;
    private readonly ICurrentTenant _currentTenant;

    private const decimal MaxAmount =
        9999999999999999.99m;

    public PaymentService(
        RentHubDbContext context,
        ICurrentTenant currentTenant)
    {
        _context = context;
        _currentTenant = currentTenant;
    }

    // RECORD PAYMENT

    public async Task<PaymentResult> CreateAsync(
        CreatePaymentDto request,
        CancellationToken cancellationToken = default)
    {
        var organizationId = _currentTenant.OrganizationId;
        var userId = _currentTenant.UserId;

        if (organizationId == null || userId == null)
        {
            return new PaymentResult(
                PaymentOperationStatus.Unauthorized);
        }

        // Validate IDs

        if (request.InvoiceId == Guid.Empty ||
            request.RequestId == Guid.Empty)
        {
            return InvalidRequest(
                "Invoice ID and request ID are required.");
        }

        // Validate amount

        if (request.Amount <= 0 ||
            request.Amount > MaxAmount ||
            decimal.Round(request.Amount, 2) != request.Amount)
        {
            return InvalidRequest(
                "Invalid payment amount.");
        }

        // Validate payment method

        if (!Enum.IsDefined(request.Method))
        {
            return InvalidRequest(
                "Invalid payment method.");
        }

        // Validate text lengths

        if (request.ReferenceNumber?.Length > 100 ||
            request.Notes?.Length > 1000)
        {
            return InvalidRequest(
                "Reference number or notes are too long.");
        }

        // Normalize optional fields

        var referenceNumber =
            string.IsNullOrWhiteSpace(request.ReferenceNumber)
                ? null
                : request.ReferenceNumber.Trim();

        var notes =
            string.IsNullOrWhiteSpace(request.Notes)
                ? null
                : request.Notes.Trim();

        // Non-cash payments require reference numbers

        if (request.Method != PaymentMethod.Cash &&
            referenceNumber == null)
        {
            return InvalidRequest(
                "A reference number is required for non-cash payments.");
        }

        try
        {
            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable,
                    cancellationToken);

            // Retrieve invoice

            var invoice = await _context.Invoices
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x => x.Id == request.InvoiceId &&
                         x.OrganizationId == organizationId.Value,
                    cancellationToken);

            if (invoice == null)
            {
                return new PaymentResult(
                    PaymentOperationStatus.InvoiceNotFound);
            }

            // Check for duplicate payment requests

            var existingPayment =
                await _context.PaymentTransactions
                    .AsNoTracking()
                    .FirstOrDefaultAsync(
                        x => x.OrganizationId == organizationId.Value &&
                             x.RequestId == request.RequestId,
                        cancellationToken);

            if (existingPayment != null)
            {
                // Same operation being retried

                if (existingPayment.ReservationId ==
                        invoice.ReservationId &&
                    existingPayment.Kind ==
                        PaymentKind.RentalPayment &&
                    existingPayment.Amount == request.Amount &&
                    existingPayment.Method == request.Method &&
                    existingPayment.ReferenceNumber == referenceNumber &&
                    existingPayment.Notes == notes)
                {
                    return new PaymentResult(
                        PaymentOperationStatus.AlreadyRecorded,
                        MapToDto(existingPayment));
                }

                return new PaymentResult(
                    PaymentOperationStatus.Conflict,
                    Message:
                        "Request ID has already been used for another transaction.");
            }

            // Calculate existing payments

            var totalPaid =
                await _context.PaymentTransactions
                    .Where(x =>
                        x.OrganizationId == organizationId.Value &&
                        x.ReservationId == invoice.ReservationId &&
                        (x.Kind == PaymentKind.RentalPayment ||
                         x.Kind == PaymentKind.DepositAppliedToCharges))
                    .SumAsync(
                        x => x.Amount,
                        cancellationToken);

            // Calculate outstanding invoice balance

            var outstandingBalance =
                invoice.TotalAmount - totalPaid;

            // Prevent overpayment

            if (request.Amount > outstandingBalance)
            {
                return new PaymentResult(
                    PaymentOperationStatus.Overpayment,
                    Message:
                        $"Payment exceeds the outstanding balance of NPR {outstandingBalance:F2}.");
            }

            // Create payment transaction

            var payment = new PaymentTransaction
            {
                Id = Guid.NewGuid(),

                OrganizationId = organizationId.Value,

                ReservationId = invoice.ReservationId,

                RequestId = request.RequestId,

                Kind = PaymentKind.RentalPayment,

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
            return PaymentConflict();
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException
            { Number: 2601 or 2627 or 1205 })
        {
            return PaymentConflict();
        }
        catch (SqlException ex)
            when (ex.Number is 2601 or 2627 or 1205)
        {
            return PaymentConflict();
        }
    }

    // GET PAYMENT BY ID

    public async Task<PaymentDto?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var organizationId = _currentTenant.OrganizationId;

        if (organizationId == null)
        {
            return null;
        }

        var payment = await _context.PaymentTransactions
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.Id == id &&
                     x.OrganizationId == organizationId.Value,
                cancellationToken);

        return payment == null
            ? null
            : MapToDto(payment);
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

    // INVALID REQUEST

    private static PaymentResult InvalidRequest(
        string message)
    {
        return new PaymentResult(
            PaymentOperationStatus.InvalidRequest,
            Message: message);
    }

    // TRANSACTION CONFLICT

    private static PaymentResult PaymentConflict()
    {
        return new PaymentResult(
            PaymentOperationStatus.Conflict,
            Message:
                "Payment conflict. Refresh and retry using the same request ID.");
    }
}