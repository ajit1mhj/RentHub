using System;
using System.Collections.Generic;
using System.Text;
using System.Data;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using RentHub.Application.DTOs.Reports;
using RentHub.Application.Interfaces;
using RentHub.Domain.Enums;
using RentHub.Infrastructure.Data;

namespace RentHub.Infrastructure.Services;

public class ReportService : IReportService
{
    private readonly RentHubDbContext _context;
    private readonly ICurrentTenant _currentTenant;

    private const int NepalOffsetMinutes = 345;

    public ReportService(
        RentHubDbContext context,
        ICurrentTenant currentTenant)
    {
        _context = context;
        _currentTenant = currentTenant;
    }

    public async Task<FinancialReportDto?> GetFinancialReportAsync(
        FinancialReportQueryDto query,
        CancellationToken cancellationToken = default)
    {
        var organizationId = _currentTenant.OrganizationId;

        if (organizationId == null)
        {
            return null;
        }

        // Determine reporting year

        var nepalOffset =
            TimeSpan.FromMinutes(NepalOffsetMinutes);

        var year = query.Year ??
            DateTimeOffset.UtcNow.ToOffset(nepalOffset).Year;

        if (year < 2000 || year > 2100)
        {
            throw new ArgumentOutOfRangeException(
                nameof(query.Year));
        }

        // Calculate reporting period in UTC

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

        // Start consistent read transaction

        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        // Tenant invoice query

        var invoices = _context.Invoices
            .AsNoTracking()
            .Where(x =>
                x.OrganizationId == organizationId.Value);

        // Tenant payment query

        var payments = _context.PaymentTransactions
            .AsNoTracking()
            .Where(x =>
                x.OrganizationId == organizationId.Value);

        // ==========================================
        // MONTHLY INVOICED REVENUE
        // ==========================================

        var monthlyInvoices = await invoices
            .Where(x =>
                x.IssuedAtUtc >= startDate &&
                x.IssuedAtUtc < endDate)
            .GroupBy(x =>
                x.IssuedAtUtc
                    .AddMinutes(NepalOffsetMinutes)
                    .Month)
            .Select(group => new
            {
                Month = group.Key,

                InvoiceCount = group.Count(),

                RentalCharges = group.Sum(
                    x => x.RentalAmount),

                LateFees = group.Sum(
                    x => x.LateFee),

                DamageFees = group.Sum(
                    x => x.DamageFee)
            })
            .ToListAsync(cancellationToken);

        // ==========================================
        // MONTHLY PAYMENT TRANSACTIONS
        // ==========================================

        var monthlyPayments = await payments
            .Where(x =>
                x.RecordedAtUtc >= startDate &&
                x.RecordedAtUtc < endDate)
            .GroupBy(x => new
            {
                Month = x.RecordedAtUtc
                    .AddMinutes(NepalOffsetMinutes)
                    .Month,

                x.Kind
            })
            .Select(group => new
            {
                group.Key.Month,

                group.Key.Kind,

                Amount = group.Sum(x => x.Amount)
            })
            .ToListAsync(cancellationToken);

        // Helper to retrieve transaction amounts

        decimal GetMonthlyPayment(
            int month,
            PaymentKind kind)
        {
            return monthlyPayments
                .FirstOrDefault(x =>
                    x.Month == month &&
                    x.Kind == kind)
                ?.Amount ?? 0m;
        }

        // ==========================================
        // GENERATE ALL 12 MONTHS
        // ==========================================

        var months = Enumerable.Range(1, 12)
            .Select(month =>
            {
                var invoice = monthlyInvoices
                    .FirstOrDefault(x =>
                        x.Month == month);

                var totals = new FinancialTotalsDto(
                    invoice?.InvoiceCount ?? 0,

                    invoice?.RentalCharges ?? 0m,

                    invoice?.LateFees ?? 0m,

                    invoice?.DamageFees ?? 0m,

                    GetMonthlyPayment(
                        month,
                        PaymentKind.RentalPayment),

                    GetMonthlyPayment(
                        month,
                        PaymentKind.DepositReceived),

                    GetMonthlyPayment(
                        month,
                        PaymentKind.DepositRefund),

                    GetMonthlyPayment(
                        month,
                        PaymentKind.DepositAppliedToCharges)
                );

                return new MonthlyRevenueDto(
                    month,

                    CultureInfo.InvariantCulture
                        .DateTimeFormat
                        .GetMonthName(month),

                    totals
                );
            })
            .ToList();

        // ==========================================
        // ANNUAL TOTALS
        // ==========================================

        var yearTotals = new FinancialTotalsDto(
            months.Sum(x =>
                x.Totals.InvoiceCount),

            months.Sum(x =>
                x.Totals.RentalCharges),

            months.Sum(x =>
                x.Totals.LateFees),

            months.Sum(x =>
                x.Totals.DamageFees),

            months.Sum(x =>
                x.Totals.RentalPayments),

            months.Sum(x =>
                x.Totals.DepositReceived),

            months.Sum(x =>
                x.Totals.DepositRefunded),

            months.Sum(x =>
                x.Totals.DepositApplied)
        );

        // ==========================================
        // ALL-TIME INVOICED AMOUNT
        // ==========================================

        var totalInvoiced = await invoices
            .SumAsync(
                x => (decimal?)x.TotalAmount,
                cancellationToken) ?? 0m;

        // ==========================================
        // ALL-TIME PAYMENT TOTALS
        // ==========================================

        var paymentTotals = await payments
            .GroupBy(x => x.Kind)
            .Select(group => new
            {
                Kind = group.Key,

                Amount = group.Sum(x => x.Amount)
            })
            .ToListAsync(cancellationToken);

        decimal GetPaymentTotal(PaymentKind kind)
        {
            return paymentTotals
                .FirstOrDefault(x =>
                    x.Kind == kind)
                ?.Amount ?? 0m;
        }

        // ==========================================
        // COUNT OUTSTANDING INVOICES
        // ==========================================

        var outstandingInvoiceCount =
            await invoices.CountAsync(
                invoice =>
                    invoice.TotalAmount >
                    (
                        payments
                            .Where(payment =>
                                payment.ReservationId ==
                                    invoice.ReservationId &&
                                (
                                    payment.Kind ==
                                        PaymentKind.RentalPayment ||
                                    payment.Kind ==
                                        PaymentKind.DepositAppliedToCharges
                                ))
                            .Sum(payment =>
                                (decimal?)payment.Amount) ?? 0m
                    ),
                cancellationToken);

        // ==========================================
        // CURRENT FINANCIAL BALANCES
        // ==========================================

        var balances = new FinancialBalancesDto(
            totalInvoiced,

            GetPaymentTotal(
                PaymentKind.RentalPayment),

            GetPaymentTotal(
                PaymentKind.DepositReceived),

            GetPaymentTotal(
                PaymentKind.DepositRefund),

            GetPaymentTotal(
                PaymentKind.DepositAppliedToCharges),

            outstandingInvoiceCount
        );

        var generatedAt = DateTimeOffset.UtcNow;

        await transaction.CommitAsync(
            cancellationToken);

        // ==========================================
        // RETURN REPORT
        // ==========================================

        return new FinancialReportDto(
            year,
            "NPR",
            generatedAt,
            yearTotals,
            months,
            balances
        );
    }
}