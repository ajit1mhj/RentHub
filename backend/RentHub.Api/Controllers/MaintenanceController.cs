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
}