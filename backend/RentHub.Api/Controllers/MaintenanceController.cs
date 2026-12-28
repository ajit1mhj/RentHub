using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RentHub.Application.Common;
using RentHub.Application.DTOs.Maintenance;
using RentHub.Application.Interfaces;

namespace RentHub.Api.Controllers;

[ApiController]
[Route("api/maintenance")]
[Authorize(Roles =
    AppRoles.Owner + "," +
    AppRoles.Manager + "," +
    AppRoles.Staff + "," +
    AppRoles.Accountant)]
public class MaintenanceController : ControllerBase
{
    private readonly IMaintenanceService _maintenanceService;

    public MaintenanceController(
        IMaintenanceService maintenanceService)
    {
        _maintenanceService = maintenanceService;
    }

    // CREATE MAINTENANCE
    // POST: api/maintenance

    [HttpPost]
    [Authorize(Roles =
        AppRoles.Owner + "," +
        AppRoles.Manager)]
    public async Task<IActionResult> Create(
        CreateMaintenanceDto request,
        CancellationToken cancellationToken)
    {
        var result = await _maintenanceService.CreateAsync(
            request,
            cancellationToken);

        return result.Status switch
        {
            MaintenanceOperationStatus.Success =>
                CreatedAtAction(
                    nameof(GetById),
                    new
                    {
                        id = result.Maintenance!.Id
                    },
                    new
                    {
                        maintenance = result.Maintenance,
                        confirmedReservationCount =
                            result.ConfirmedReservationCount
                    }),

            MaintenanceOperationStatus.AssetNotFound =>
                NotFound(new
                {
                    message = "Asset not found."
                }),

            MaintenanceOperationStatus.InvalidRequest =>
                BadRequest(new
                {
                    message = result.Message
                }),

            MaintenanceOperationStatus.AssetUnavailable or
            MaintenanceOperationStatus.AlreadyExists or
            MaintenanceOperationStatus.Conflict =>
                Conflict(new
                {
                    message = result.Message
                }),

            MaintenanceOperationStatus.Unauthorized =>
                Unauthorized(),

            _ => StatusCode(500)
        };
    }

    // GET MAINTENANCE BY ID
    // GET: api/maintenance/{id}

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var maintenance =
            await _maintenanceService.GetByIdAsync(
                id,
                cancellationToken);

        if (maintenance == null)
        {
            return NotFound(new
            {
                message = "Maintenance record not found."
            });
        }

        return Ok(maintenance);
    }

    [HttpPatch("{id:guid}/start")]
    [Authorize(Roles =
    AppRoles.Owner + "," +
    AppRoles.Manager)]
    public async Task<IActionResult> Start(
    Guid id,
    CancellationToken cancellationToken)
    {
        var result = await _maintenanceService.StartAsync(
            id,
            cancellationToken);

        return HandleTransitionResult(result);
    }

    [HttpPatch("{id:guid}/complete")]
    [Authorize(Roles =
    AppRoles.Owner + "," +
    AppRoles.Manager)]
    public async Task<IActionResult> Complete(
    Guid id,
    CompleteMaintenanceDto request,
    CancellationToken cancellationToken)
    {
        var result = await _maintenanceService.CompleteAsync(
            id,
            request,
            cancellationToken);

        return HandleTransitionResult(result);
    }

    [HttpPatch("{id:guid}/cancel")]
    [Authorize(Roles =
    AppRoles.Owner + "," +
    AppRoles.Manager)]
    public async Task<IActionResult> Cancel(
    Guid id,
    CancelMaintenanceDto request,
    CancellationToken cancellationToken)
    {
        var result = await _maintenanceService.CancelAsync(
            id,
            request,
            cancellationToken);

        return HandleTransitionResult(result);
    }

    private IActionResult HandleTransitionResult(
    MaintenanceResult result)
    {
        return result.Status switch
        {
            MaintenanceOperationStatus.Success =>
                Ok(result.Maintenance),

            MaintenanceOperationStatus.NotFound =>
                NotFound(new
                {
                    message = "Maintenance record not found."
                }),

            MaintenanceOperationStatus.InvalidRequest =>
                BadRequest(new
                {
                    message = result.Message
                }),

            MaintenanceOperationStatus.InvalidStatus or
            MaintenanceOperationStatus.AssetUnavailable or
            MaintenanceOperationStatus.Conflict =>
                Conflict(new
                {
                    message = result.Message
                }),

            MaintenanceOperationStatus.Unauthorized =>
                Unauthorized(),

            _ => StatusCode(500)
        };
    }

    // GET ALL MAINTENANCE RECORDS
    // GET: api/maintenance


    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] MaintenanceQueryDto query,
        CancellationToken cancellationToken)
    {
        var result = await _maintenanceService.GetAllAsync(
            query,
            cancellationToken);

        return Ok(result);
    }

    // GET MAINTENANCE STATISTICS
    // GET: api/maintenance/stats

    [HttpGet("stats")]
    [Authorize(Roles =
        AppRoles.Owner + "," +
        AppRoles.Manager + "," +
        AppRoles.Accountant)]
    [ResponseCache(
        NoStore = true,
        Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> GetStats(
        [FromQuery] MaintenanceStatsQueryDto query,
        CancellationToken cancellationToken)
    {
        var result = await _maintenanceService.GetStatsAsync(
            query,
            cancellationToken);

        if (result == null)
        {
            return Unauthorized();
        }

        return Ok(result);
    }
}