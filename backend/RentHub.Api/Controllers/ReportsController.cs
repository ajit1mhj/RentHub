using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RentHub.Application.Common;
using RentHub.Application.DTOs.Reports;
using RentHub.Application.Interfaces;

namespace RentHub.Api.Controllers;

[ApiController]
[Route("api/reports")]
[Authorize(Roles =
    AppRoles.Owner + "," +
    AppRoles.Manager + "," +
    AppRoles.Accountant)]
public class ReportsController : ControllerBase
{
    private readonly IReportService _reportService;

    public ReportsController(
        IReportService reportService)
    {
        _reportService = reportService;
    }

    // GET: api/reports/financial

    [HttpGet("financial")]
    [ResponseCache(
        NoStore = true,
        Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> GetFinancialReport(
        [FromQuery] FinancialReportQueryDto query,
        CancellationToken cancellationToken)
    {
        var report =
            await _reportService.GetFinancialReportAsync(
                query,
                cancellationToken);

        if (report == null)
        {
            return Unauthorized();
        }

        return Ok(report);
    }
}