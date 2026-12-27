using System;
using System.Collections.Generic;
using System.Text;
namespace RentHub.Application.DTOs.Reports;

public record FinancialReportDto(
    int Year,
    string Currency,
    DateTimeOffset GeneratedAtUtc,
    FinancialTotalsDto YearTotals,
    IReadOnlyList<MonthlyRevenueDto> Months,
    FinancialBalancesDto CurrentBalances
);