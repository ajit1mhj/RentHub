using System;
using System.Collections.Generic;
using System.Text;
namespace RentHub.Application.DTOs.Reports;

public record FinancialTotalsDto(
    int InvoiceCount,
    decimal RentalCharges,
    decimal LateFees,
    decimal DamageFees,
    decimal RentalPayments,
    decimal DepositReceived,
    decimal DepositRefunded,
    decimal DepositApplied)
{
    public decimal InvoicedAmount =>
        RentalCharges + LateFees + DamageFees;

    public decimal InvoiceSettlements =>
        RentalPayments + DepositApplied;

    public decimal NetCashMovement =>
        RentalPayments +
        DepositReceived -
        DepositRefunded;
}