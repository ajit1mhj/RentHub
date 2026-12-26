using System;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using RentHub.Application.Common;
using RentHub.Application.DTOs.Invoices;
using RentHub.Application.DTOs.Payments;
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

    // ==========================================
    // GENERATE INVOICE
    // ==========================================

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

    // ==========================================
    // GET INVOICE BY ID
    // ==========================================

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

    // ==========================================
    // GET ALL INVOICES
    // ==========================================

    public async Task<PagedResult<InvoiceBalanceDto>> GetAllAsync(
        InvoiceQueryDto query,
        CancellationToken cancellationToken = default)
    {
        var organizationId = _currentTenant.OrganizationId;

        var page = Math.Max(query.Page, 1);

        var pageSize = Math.Clamp(
            query.PageSize, 1, 100);

        if (organizationId == null)
        {
            return new PagedResult<InvoiceBalanceDto>(
                Array.Empty<InvoiceBalanceDto>(),
                page,
                pageSize,
                0);
        }

        var invoices = InvoiceBalances(
            organizationId.Value);

        // Search

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();

            invoices = invoices.Where(x =>
                x.InvoiceNumber.Contains(search) ||
                x.ReservationCode.Contains(search) ||
                x.CustomerName.Contains(search));
        }

        // Filter by customer

        if (query.CustomerId.HasValue)
        {
            invoices = invoices.Where(x =>
                x.CustomerId == query.CustomerId.Value);
        }

        // Filter by payment status

        if (query.Status.HasValue)
        {
            invoices = query.Status.Value switch
            {
                InvoicePaymentStatus.Unpaid =>
                    invoices.Where(x =>
                        x.TotalAmount > 0 &&
                        x.PaidAmount == 0),

                InvoicePaymentStatus.PartiallyPaid =>
                    invoices.Where(x =>
                        x.PaidAmount > 0 &&
                        x.PaidAmount < x.TotalAmount),

                InvoicePaymentStatus.Paid =>
                    invoices.Where(x =>
                        x.PaidAmount >= x.TotalAmount),

                _ => invoices.Where(x => false)
            };
        }

        // Count matching invoices

        var totalCount = await invoices.CountAsync(
            cancellationToken);

        var offset = (long)(page - 1) * pageSize;

        if (offset >= totalCount)
        {
            return new PagedResult<InvoiceBalanceDto>(
                Array.Empty<InvoiceBalanceDto>(),
                page,
                pageSize,
                totalCount);
        }

        // Pagination

        var rows = await invoices
            .OrderByDescending(x => x.IssuedAtUtc)
            .ThenBy(x => x.Id)
            .Skip((int)offset)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var items = rows
            .Select(MapBalance)
            .ToList();

        return new PagedResult<InvoiceBalanceDto>(
            items,
            page,
            pageSize,
            totalCount);
    }

    // ==========================================
    // GET INVOICE BALANCE
    // ==========================================

    public async Task<InvoiceBalanceDto?> GetBalanceAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var organizationId = _currentTenant.OrganizationId;

        if (organizationId == null)
        {
            return null;
        }

        var invoice = await InvoiceBalances(
                organizationId.Value)
            .FirstOrDefaultAsync(
                x => x.Id == id,
                cancellationToken);

        return invoice == null
            ? null
            : MapBalance(invoice);
    }

    // ==========================================
    // GET PAYMENT HISTORY
    // ==========================================

    public async Task<PagedResult<PaymentDto>?> GetPaymentsAsync(
        Guid invoiceId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var organizationId = _currentTenant.OrganizationId;

        if (organizationId == null)
        {
            return null;
        }

        // Find reservation associated with invoice

        var reservationId = await _context.Invoices
            .AsNoTracking()
            .Where(x =>
                x.Id == invoiceId &&
                x.OrganizationId == organizationId.Value)
            .Select(x => (Guid?)x.ReservationId)
            .FirstOrDefaultAsync(cancellationToken);

        if (reservationId == null)
        {
            return null;
        }

        // Retrieve financial transactions

        var payments = _context.PaymentTransactions
            .AsNoTracking()
            .Where(x =>
                x.OrganizationId == organizationId.Value &&
                x.ReservationId == reservationId.Value);

        // Pagination

        page = Math.Max(page, 1);

        pageSize = Math.Clamp(pageSize, 1, 100);

        var totalCount = await payments.CountAsync(
            cancellationToken);

        var offset = (long)(page - 1) * pageSize;

        if (offset >= totalCount)
        {
            return new PagedResult<PaymentDto>(
                Array.Empty<PaymentDto>(),
                page,
                pageSize,
                totalCount);
        }

        var items = await payments
            .OrderByDescending(x => x.RecordedAtUtc)
            .ThenBy(x => x.Id)
            .Skip((int)offset)
            .Take(pageSize)
            .Select(x => new PaymentDto(
                x.Id,
                x.OrganizationId,
                x.ReservationId,
                x.RequestId,
                x.Kind,
                x.Method,
                x.Amount,
                x.ReferenceNumber,
                x.Notes,
                x.RecordedAtUtc,
                x.RecordedByUserId
            ))
            .ToListAsync(cancellationToken);

        return new PagedResult<PaymentDto>(
            items,
            page,
            pageSize,
            totalCount);
    }

    // ==========================================
    // REUSABLE INVOICE BALANCE QUERY
    // ==========================================

    private IQueryable<InvoiceBalanceRow> InvoiceBalances(
        Guid organizationId)
    {
        var payments = _context.PaymentTransactions
            .AsNoTracking()
            .Where(x =>
                x.OrganizationId == organizationId &&
                (
                    x.Kind == PaymentKind.RentalPayment ||
                    x.Kind == PaymentKind.DepositAppliedToCharges
                ));

        return _context.Invoices
            .AsNoTracking()
            .Where(x =>
                x.OrganizationId == organizationId)
            .Select(invoice => new InvoiceBalanceRow
            {
                Id = invoice.Id,

                ReservationId = invoice.ReservationId,

                CustomerId =
                    invoice.Reservation.CustomerId,

                InvoiceNumber = invoice.InvoiceNumber,

                ReservationCode =
                    invoice.Reservation.ReservationCode,

                CustomerName =
                    invoice.Reservation.Customer.FullName,

                TotalAmount = invoice.TotalAmount,

                RentalPayments = payments
                    .Where(x =>
                        x.ReservationId == invoice.ReservationId &&
                        x.Kind == PaymentKind.RentalPayment)
                    .Sum(x => (decimal?)x.Amount) ?? 0m,

                DepositApplied = payments
                    .Where(x =>
                        x.ReservationId == invoice.ReservationId &&
                        x.Kind ==
                            PaymentKind.DepositAppliedToCharges)
                    .Sum(x => (decimal?)x.Amount) ?? 0m,

                PaidAmount = payments
                    .Where(x =>
                        x.ReservationId == invoice.ReservationId)
                    .Sum(x => (decimal?)x.Amount) ?? 0m,

                IssuedAtUtc = invoice.IssuedAtUtc
            });
    }

    // ==========================================
    // CALCULATE PAYMENT STATUS
    // ==========================================

    private static InvoicePaymentStatus CalculatePaymentStatus(
        decimal totalAmount,
        decimal paidAmount)
    {
        if (paidAmount >= totalAmount)
        {
            return InvoicePaymentStatus.Paid;
        }

        if (paidAmount > 0)
        {
            return InvoicePaymentStatus.PartiallyPaid;
        }

        return InvoicePaymentStatus.Unpaid;
    }

    // ==========================================
    // MAP INVOICE BALANCE
    // ==========================================

    private static InvoiceBalanceDto MapBalance(
        InvoiceBalanceRow row)
    {
        var outstandingBalance = Math.Max(
            0m,
            row.TotalAmount - row.PaidAmount);

        var paymentStatus = CalculatePaymentStatus(
            row.TotalAmount,
            row.PaidAmount);

        return new InvoiceBalanceDto(
            row.Id,
            row.ReservationId,
            row.InvoiceNumber,
            row.ReservationCode,
            row.CustomerName,
            row.TotalAmount,
            row.RentalPayments,
            row.DepositApplied,
            row.PaidAmount,
            outstandingBalance,
            paymentStatus,
            row.IssuedAtUtc
        );
    }

    // ==========================================
    // MAP INVOICE TO DTO
    // ==========================================

    private static InvoiceDto MapToDto(
        Invoice invoice)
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

    // ==========================================
    // INVALID REQUEST
    // ==========================================

    private static InvoiceResult InvalidRequest(
        string message)
    {
        return new InvoiceResult(
            InvoiceOperationStatus.InvalidRequest,
            Message: message);
    }

    // ==========================================
    // INVOICE CONFLICT
    // ==========================================

    private static InvoiceResult InvoiceConflict()
    {
        return new InvoiceResult(
            InvoiceOperationStatus.Conflict,
            Message:
                "Invoice generation conflict. Refresh and try again.");
    }

    // ==========================================
    // INTERNAL INVOICE BALANCE MODEL
    // ==========================================

    private class InvoiceBalanceRow
    {
        public Guid Id { get; set; }

        public Guid ReservationId { get; set; }

        public Guid CustomerId { get; set; }

        public string InvoiceNumber { get; set; }
            = string.Empty;

        public string ReservationCode { get; set; }
            = string.Empty;

        public string CustomerName { get; set; }
            = string.Empty;

        public decimal TotalAmount { get; set; }

        public decimal RentalPayments { get; set; }

        public decimal DepositApplied { get; set; }

        public decimal PaidAmount { get; set; }

        public DateTimeOffset IssuedAtUtc { get; set; }
    }
}