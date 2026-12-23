using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using RentHub.Application.Common;
using RentHub.Application.DTOs.Reservations;
using RentHub.Application.Interfaces;

namespace RentHub.Api.Controllers;

[ApiController]
[Route("api/reservations")]
[Authorize(Roles =
    AppRoles.Owner + "," +
    AppRoles.Manager + "," +
    AppRoles.Staff + "," +
    AppRoles.Accountant)]
public class ReservationsController : ControllerBase
{
    private readonly IReservationService _reservationService;

    public ReservationsController(
        IReservationService reservationService)
    {
        _reservationService = reservationService;
    }

    // CREATE RESERVATION

    [HttpPost]
    [Authorize(Roles =
        AppRoles.Owner + "," +
        AppRoles.Manager + "," +
        AppRoles.Staff)]
    public async Task<IActionResult> Create(
        [FromBody] CreateReservationDto request,
        CancellationToken cancellationToken)
    {
        var result = await _reservationService.CreateAsync(
            request,
            cancellationToken);

        return result.Status switch
        {
            ReservationOperationStatus.Success =>
                CreatedAtAction(
                    nameof(GetById),
                    new { id = result.Reservation!.Id },
                    result.Reservation),

            ReservationOperationStatus.InvalidRequest =>
                BadRequest(new
                {
                    message = result.Message
                }),

            ReservationOperationStatus.CustomerNotFound =>
                NotFound(new
                {
                    message = "Customer not found."
                }),

            ReservationOperationStatus.InactiveCustomer =>
                Conflict(new
                {
                    message = "Customer is inactive."
                }),

            ReservationOperationStatus.AssetNotFound =>
                NotFound(new
                {
                    message = "One or more assets were not found."
                }),

            ReservationOperationStatus.AssetUnavailable =>
                Conflict(new
                {
                    message = result.Message
                }),

            ReservationOperationStatus.Conflict =>
                Conflict(new
                {
                    message = result.Message
                }),

            _ => StatusCode(500)
        };
    }

    // GET RESERVATION BY ID

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var reservation =
            await _reservationService.GetByIdAsync(
                id,
                cancellationToken);

        if (reservation == null)
        {
            return NotFound(new
            {
                message = "Reservation not found."
            });
        }

        return Ok(reservation);
    }
    [HttpGet]
    public async Task<IActionResult> GetAll(
    [FromQuery] ReservationQueryDto query,
    CancellationToken cancellationToken)
    {
        var result = await _reservationService.GetAllAsync(
            query,
            cancellationToken);

        return Ok(result);
    }
    [HttpPatch("{id:guid}/cancel")]
    [Authorize(Roles =
    AppRoles.Owner + "," +
    AppRoles.Manager)]
    public async Task<IActionResult> Cancel(
    Guid id,
    CancellationToken cancellationToken)
    {
        var result = await _reservationService.CancelAsync(
            id,
            cancellationToken);

        return result.Status switch
        {
            ReservationOperationStatus.Success =>
                Ok(result.Reservation),

            ReservationOperationStatus.NotFound =>
                NotFound(new
                {
                    message = "Reservation not found."
                }),

            ReservationOperationStatus.InvalidStatus =>
                Conflict(new
                {
                    message = result.Message
                }),

            ReservationOperationStatus.Conflict =>
                Conflict(new
                {
                    message = result.Message
                }),

            _ => StatusCode(500)
        };
    }
    [HttpGet("stats")]
    public async Task<IActionResult> GetStats(
    CancellationToken cancellationToken)
    {
        var result = await _reservationService.GetStatsAsync(
            cancellationToken);

        return Ok(result);
    }
    [HttpPatch("{id:guid}/checkout")]
    [Authorize(Roles =
    AppRoles.Owner + "," +
    AppRoles.Manager + "," +
    AppRoles.Staff)]
    public async Task<IActionResult> Checkout(
    Guid id,
    [FromBody] CheckoutReservationDto request,
    CancellationToken cancellationToken)
    {
        var result = await _reservationService.CheckoutAsync(
            id,
            request,
            cancellationToken);

        return result.Status switch
        {
            ReservationOperationStatus.Success =>
                Ok(result.Reservation),

            ReservationOperationStatus.NotFound =>
                NotFound(new
                {
                    message = "Reservation not found."
                }),

            ReservationOperationStatus.InvalidRequest =>
                BadRequest(new
                {
                    message = result.Message
                }),

            ReservationOperationStatus.InvalidStatus or
            ReservationOperationStatus.InactiveCustomer or
            ReservationOperationStatus.AssetUnavailable or
            ReservationOperationStatus.Conflict =>
                Conflict(new
                {
                    message = result.Message
                }),

            _ => StatusCode(500)
        };
    }
    [HttpPatch("{id:guid}/return")]
    [Authorize(Roles =
    AppRoles.Owner + "," +
    AppRoles.Manager + "," +
    AppRoles.Staff)]
    public async Task<IActionResult> Return(
    Guid id,
    [FromBody] ReturnReservationDto request,
    CancellationToken cancellationToken)
    {
        var result = await _reservationService.ReturnAsync(
            id,
            request,
            cancellationToken);

        return result.Status switch
        {
            ReservationOperationStatus.Success =>
                Ok(result.Reservation),

            ReservationOperationStatus.NotFound =>
                NotFound(new
                {
                    message = "Reservation not found."
                }),

            ReservationOperationStatus.InvalidRequest =>
                BadRequest(new
                {
                    message = result.Message
                }),

            ReservationOperationStatus.InvalidStatus or
            ReservationOperationStatus.Conflict =>
                Conflict(new
                {
                    message = result.Message
                }),

            _ => StatusCode(500)
        };
    }
}