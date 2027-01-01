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

    // GET: api/audit-logs/timeline/{entityType}/{id}

    [HttpGet("timeline/{entityType}/{id:guid}")]
    public async Task<IActionResult> GetTimeline(
        string entityType,
        Guid id,
        [FromQuery] AuditLogQueryDto query,
        CancellationToken cancellationToken)
    {
        if (id == Guid.Empty)
        {
            return BadRequest(new
            {
                message = "Invalid entity ID."
            });
        }

        // Set timeline from the route

        query.TimelineAssetId = null;
        query.TimelineReservationId = null;
        query.TimelineCustomerId = null;

        switch (entityType.ToLowerInvariant())
        {
            case "assets":
                query.TimelineAssetId = id;
                break;

            case "reservations":
                query.TimelineReservationId = id;
                break;

            case "customers":
                query.TimelineCustomerId = id;
                break;

            default:
                return BadRequest(new
                {
                    message = "Invalid timeline entity type."
                });
        }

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