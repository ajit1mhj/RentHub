using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RentHub.Application.Common;
using RentHub.Application.DTOs.AuditLogs;
using RentHub.Application.Interfaces;

namespace RentHub.Api.Controllers;

[ApiController]
[Route("api/audit-logs")]
[Authorize(Roles = AppRoles.Owner)]
[ResponseCache(
    NoStore = true,
    Location = ResponseCacheLocation.None)]
public class AuditLogsController : ControllerBase
{
    private readonly IAuditLogService _auditLogService;

    public AuditLogsController(
        IAuditLogService auditLogService)
    {
        _auditLogService = auditLogService;
    }

    // GET: api/audit-logs

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] AuditLogQueryDto query,
        CancellationToken cancellationToken)
    {
        var result = await _auditLogService.GetAllAsync(
            query,
            cancellationToken);

        if (result == null)
        {
            return Unauthorized();
        }

        return Ok(result);
    }
}