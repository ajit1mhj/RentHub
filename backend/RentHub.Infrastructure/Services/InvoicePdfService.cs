using System;
using System.Collections.Generic;
using System.Text;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using RentHub.Application.DTOs.Invoices;
using RentHub.Application.Interfaces;
using RentHub.Domain.Entities;
using RentHub.Domain.Enums;
using RentHub.Infrastructure.Data;

namespace RentHub.Infrastructure.Services;

public class InvoicePdfService : IInvoicePdfService
{
    private readonly RentHubDbContext _context;
    private readonly ICurrentTenant _currentTenant;

    public InvoicePdfService(
        RentHubDbContext context,
        ICurrentTenant currentTenant)
    {
        _context = context;
        _currentTenant = currentTenant;
    }

    // GENERATE PDF

    public async Task<InvoicePdfResult?> GenerateAsync(
        Guid invoiceId,
        CancellationToken cancellationToken = default)
    {
        var organizationId = _currentTenant.OrganizationId;

        if (organizationId == null)
        {
            return null;
        }

        // Retrieve invoice and related information

        var invoice = await _context.Invoices
            .AsNoTracking()
            .Include(x => x.Organization)
            .Include(x => x.Reservation)
                .ThenInclude(x => x.Customer)
            .Include(x => x.Reservation)
                .ThenInclude(x => x.Items)
                    .ThenInclude(x => x.Asset)
            .FirstOrDefaultAsync(
                x => x.Id == invoiceId &&
                     x.OrganizationId == organizationId.Value,
                cancellationToken);

        if (invoice == null)
        {
            return null;
        }

        // Retrieve transaction totals

        var transactions = await _context.PaymentTransactions
            .AsNoTracking()
            .Where(x =>
                x.OrganizationId == organizationId.Value &&
                x.ReservationId == invoice.ReservationId)
            .GroupBy(x => x.Kind)
            .Select(group => new
            {
                Kind = group.Key,
                Amount = group.Sum(x => x.Amount)
            })
            .ToListAsync(cancellationToken);

        decimal GetTotal(PaymentKind kind)
        {
            return transactions
                .FirstOrDefault(x => x.Kind == kind)
                ?.Amount ?? 0m;
        }

        // Calculate payment and deposit information

        var rentalPayments =
            GetTotal(PaymentKind.RentalPayment);

        var depositReceived =
            GetTotal(PaymentKind.DepositReceived);

        var depositRefunded =
            GetTotal(PaymentKind.DepositRefund);

        var depositApplied =
            GetTotal(PaymentKind.DepositAppliedToCharges);

        var paidAmount =
            rentalPayments + depositApplied;

        var outstandingBalance = Math.Max(
            0m,
            invoice.TotalAmount - paidAmount);

        var depositHeld =
            depositReceived -
            depositRefunded -
            depositApplied;

        var paymentStatus =
            paidAmount >= invoice.TotalAmount
                ? "PAID"
                : paidAmount > 0
                    ? "PARTIALLY PAID"
                    : "UNPAID";

        var statusColor = paymentStatus switch
        {
            "PAID" => Colors.Green.Darken2,
            "PARTIALLY PAID" => Colors.Orange.Darken2,
            _ => Colors.Red.Darken2
        };

        var reservation = invoice.Reservation;

        var rentalDays =
            reservation.EndDate.DayNumber -
            reservation.StartDate.DayNumber;

        var generatedAt = DateTimeOffset.UtcNow
            .ToOffset(TimeSpan.FromMinutes(345));

        cancellationToken.ThrowIfCancellationRequested();

        // Generate PDF document

        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);

                page.Margin(35);

                page.PageColor(Colors.White);

                page.DefaultTextStyle(x =>
                    x.FontSize(10));

                // HEADER

                page.Header().Column(column =>
                {
                    column.Spacing(5);

                    column.Item().Row(row =>
                    {
                        row.RelativeItem().Column(left =>
                        {
                            left.Item()
                                .Text(invoice.Organization.Name)
                                .FontSize(23)
                                .Bold()
                                .FontColor(Colors.Blue.Darken3);

                            left.Item()
                                .Text("Rental Invoice")
                                .FontSize(12)
                                .FontColor(Colors.Grey.Darken1);

                            if (!string.IsNullOrWhiteSpace(
                                invoice.Organization.Email))
                            {
                                left.Item().Text(
                                    invoice.Organization.Email);
                            }
                        });

                        row.ConstantItem(135)
                            .AlignRight()
                            .Text(paymentStatus)
                            .Bold()
                            .FontColor(statusColor);
                    });

                    column.Item()
                        .PaddingTop(5)
                        .LineHorizontal(2)
                        .LineColor(Colors.Blue.Darken3);
                });

                // CONTENT

                page.Content()
                    .PaddingVertical(15)
                    .Column(column =>
                    {
                        column.Spacing(8);

                        // CUSTOMER AND INVOICE DETAILS

                        column.Item().Row(row =>
                        {
                            row.RelativeItem().Column(left =>
                            {
                                left.Spacing(4);

                                left.Item()
                                    .Text("BILL TO")
                                    .Bold()
                                    .FontColor(
                                        Colors.Grey.Darken2);

                                left.Item()
                                    .Text(
                                        reservation.Customer.FullName)
                                    .FontSize(14)
                                    .Bold();

                                if (!string.IsNullOrWhiteSpace(
                                    reservation.Customer.Phone))
                                {
                                    left.Item().Text(
                                        reservation.Customer.Phone);
                                }

                                if (!string.IsNullOrWhiteSpace(
                                    reservation.Customer.Email))
                                {
                                    left.Item().Text(
                                        reservation.Customer.Email);
                                }
                            });

                            row.RelativeItem().Column(right =>
                            {
                                right.Spacing(4);

                                right.Item()
                                    .Text("INVOICE DETAILS")
                                    .Bold();

                                right.Item().Text(
                                    $"Invoice: {invoice.InvoiceNumber}");

                                right.Item().Text(
                                    $"Issued: {FormatDate(invoice.IssuedAtUtc)}");

                                right.Item().Text(
                                    $"Reservation: {reservation.ReservationCode}");
                            });
                        });

                        // RENTAL PERIOD

                        column.Item()
                            .Background(Colors.Grey.Lighten3)
                            .Padding(10)
                            .Column(period =>
                            {
                                period.Spacing(4);

                                period.Item()
                                    .Text("Rental Period")
                                    .Bold();

                                period.Item().Text(
                                    $"From: {reservation.StartDate:dd MMM yyyy}");

                                period.Item().Text(
                                    $"Until: {reservation.EndDate:dd MMM yyyy}");

                                period.Item().Text(
                                    $"Rental duration: {rentalDays} days");

                                period.Item().Text(
                                    $"Late days: {reservation.LateDays ?? 0}");
                            });

                        // ASSET TABLE

                        column.Item()
                            .PaddingTop(5)
                            .Table(table =>
                            {
                                table.ColumnsDefinition(columns =>
                                {
                                    columns.RelativeColumn(3);
                                    columns.RelativeColumn(1);
                                    columns.RelativeColumn(2);
                                    columns.RelativeColumn(2);
                                });

                                table.Header(header =>
                                {
                                    header.Cell()
                                        .Element(HeaderCell)
                                        .Text("Asset");

                                    header.Cell()
                                        .Element(HeaderCell)
                                        .AlignRight()
                                        .Text("Days");

                                    header.Cell()
                                        .Element(HeaderCell)
                                        .AlignRight()
                                        .Text("Rate (NPR)");

                                    header.Cell()
                                        .Element(HeaderCell)
                                        .AlignRight()
                                        .Text("Amount (NPR)");
                                });

                                foreach (var item in reservation.Items
                                    .OrderBy(x => x.Asset.AssetCode)
                                    .ThenBy(x => x.AssetId))
                                {
                                    table.Cell()
                                        .Element(BodyCell)
                                        .Text(
                                            $"{item.Asset.Name}\n{item.Asset.AssetCode}");

                                    table.Cell()
                                        .Element(BodyCell)
                                        .AlignRight()
                                        .Text(rentalDays.ToString());

                                    table.Cell()
                                        .Element(BodyCell)
                                        .AlignRight()
                                        .Text(FormatNumber(item.DailyRate));

                                    table.Cell()
                                        .Element(BodyCell)
                                        .AlignRight()
                                        .Text(FormatNumber(
                                            item.DailyRate * rentalDays));
                                }
                            });

                        // INVOICE AMOUNTS

                        column.Item()
                            .PaddingTop(5)
                            .Text("Invoice Summary")
                            .FontSize(13)
                            .Bold();

                        AmountRow(
                            "Rental amount",
                            invoice.RentalAmount);

                        AmountRow(
                            "Late fee",
                            invoice.LateFee);

                        AmountRow(
                            "Damage fee",
                            invoice.DamageFee);

                        column.Item()
                            .Background(Colors.Blue.Lighten5)
                            .Padding(10)
                            .Row(row =>
                            {
                                row.RelativeItem()
                                    .Text("TOTAL INVOICE")
                                    .Bold();

                                row.RelativeItem()
                                    .AlignRight()
                                    .Text(Money(invoice.TotalAmount))
                                    .FontSize(15)
                                    .Bold()
                                    .FontColor(Colors.Blue.Darken3);
                            });

                        // PAYMENT SUMMARY

                        column.Item()
                            .Text("Payment Summary")
                            .FontSize(13)
                            .Bold();

                        AmountRow(
                            "Rental payments",
                            rentalPayments);

                        AmountRow(
                            "Deposit applied",
                            depositApplied);

                        AmountRow(
                            "Total paid",
                            paidAmount,
                            true);

                        AmountRow(
                            "Outstanding balance",
                            outstandingBalance,
                            true);

                        // SECURITY DEPOSIT SUMMARY

                        column.Item()
                            .PaddingVertical(3)
                            .LineHorizontal(1)
                            .LineColor(Colors.Grey.Lighten1);

                        column.Item()
                            .Text("Security Deposit Summary")
                            .FontSize(13)
                            .Bold();

                        AmountRow(
                            "Required deposit",
                            reservation.TotalSecurityDeposit);

                        AmountRow(
                            "Deposit received",
                            depositReceived);

                        AmountRow(
                            "Deposit refunded",
                            depositRefunded);

                        AmountRow(
                            "Deposit applied",
                            depositApplied);

                        AmountRow(
                            "Remaining deposit held",
                            depositHeld,
                            true);

                        // DAMAGE REASON

                        if (!string.IsNullOrWhiteSpace(
                            invoice.DamageFeeReason))
                        {
                            column.Item()
                                .Text("Damage Fee Reason")
                                .Bold();

                            column.Item()
                                .Text(invoice.DamageFeeReason!);
                        }

                        // ADDITIONAL NOTES

                        if (!string.IsNullOrWhiteSpace(
                            invoice.Notes))
                        {
                            column.Item()
                                .Text("Notes")
                                .Bold();

                            column.Item()
                                .Text(invoice.Notes!);
                        }

                        // GENERATION TIMESTAMP

                        column.Item()
                            .PaddingTop(10)
                            .Text(
                                $"Payment information as of {generatedAt:dd MMM yyyy, HH:mm} Nepal time.")
                            .FontSize(8)
                            .FontColor(Colors.Grey.Darken1);

                        // REUSABLE AMOUNT ROW

                        void AmountRow(
                            string label,
                            decimal amount,
                            bool emphasized = false)
                        {
                            column.Item().Row(row =>
                            {
                                var labelText = row.RelativeItem()
                                    .Text(label);

                                var amountText = row.RelativeItem()
                                    .AlignRight()
                                    .Text(Money(amount));

                                if (emphasized)
                                {
                                    labelText.Bold();
                                    amountText.Bold();
                                }
                            });
                        }
                    });

                // FOOTER

                page.Footer().AlignCenter().Text(text =>
                {
                    text.Span("Generated by RentHub | Page ");

                    text.CurrentPageNumber();

                    text.Span(" of ");

                    text.TotalPages();
                });
            });
        });

        // Generate PDF as byte array

        var pdfBytes = document.GeneratePdf();

        return new InvoicePdfResult(
            pdfBytes,
            $"{invoice.InvoiceNumber}.pdf");
    }

    // TABLE HEADER STYLE

    private static IContainer HeaderCell(
        IContainer container)
    {
        return container
            .Background(Colors.Blue.Darken3)
            .DefaultTextStyle(x =>
                x.Bold().FontColor(Colors.White))
            .Padding(7);
    }

    // TABLE BODY STYLE

    private static IContainer BodyCell(
        IContainer container)
    {
        return container
            .BorderBottom(1)
            .BorderColor(Colors.Grey.Lighten2)
            .Padding(7);
    }

    // FORMAT NUMBER

    private static string FormatNumber(decimal amount)
    {
        return amount.ToString(
            "N2",
            CultureInfo.InvariantCulture);
    }

    // FORMAT CURRENCY

    private static string Money(decimal amount)
    {
        return $"NPR {FormatNumber(amount)}";
    }

    // FORMAT DATE IN NEPAL TIME

    private static string FormatDate(DateTimeOffset date)
    {
        return date
            .ToOffset(TimeSpan.FromMinutes(345))
            .ToString(
                "dd MMM yyyy",
                CultureInfo.InvariantCulture);
    }
}