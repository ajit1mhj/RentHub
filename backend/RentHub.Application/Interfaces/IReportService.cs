using System;
using System.Collections.Generic;
using System.Text;
using RentHub.Application.DTOs.Reports;

namespace RentHub.Application.Interfaces;

public interface IReportService
{
    Task<FinancialReportDto?> GetFinancialReportAsync(
        FinancialReportQueryDto query,
        CancellationToken cancellationToken = default);
}