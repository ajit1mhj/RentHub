using System;
using System.Collections.Generic;
using System.Text;
namespace RentHub.Application.DTOs.Reports;

public record MonthlyRevenueDto(
    int Month,
    string MonthName,
    FinancialTotalsDto Totals
);