using System;
using System.Collections.Generic;
using System.Text;
namespace RentHub.Application.DTOs.Reports;

public record FinancialBalancesDto(
    decimal TotalInvoiced,
    decimal RentalPayments,
    decimal DepositReceived,
    decimal DepositRefunded,
    decimal DepositApplied,
    int OutstandingInvoiceCount)
{
    public decimal TotalSettled =>
        RentalPayments + DepositApplied;

    public decimal OutstandingBalance =>
        TotalInvoiced - TotalSettled;

    public decimal DepositHeld =>
        DepositReceived -
        DepositRefunded -
        DepositApplied;
}