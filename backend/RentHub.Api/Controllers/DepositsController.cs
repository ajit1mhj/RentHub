using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RentHub.Application.Common;
using RentHub.Application.DTOs.Deposits;
using RentHub.Application.DTOs.Payments;
using RentHub.Application.Interfaces;

namespace RentHub.Api.Controllers;

[ApiController]
[Route("api/deposits")]
[Authorize(Roles =
    AppRoles.Owner + "," +
    AppRoles.Manager + "," +
    AppRoles.Accountant)]
public class DepositsController : ControllerBase
{
    private readonly IDepositService _depositService;

    public DepositsController(
        IDepositService depositService)
    {
        _depositService = depositService;
    }

    // COLLECT DEPOSIT

    [HttpPost("{reservationId:guid}/collect")]
    public async Task<IActionResult> Collect(
        Guid reservationId,
        DepositTransactionDto request,
        CancellationToken cancellationToken)
    {
        var result = await _depositService.CollectAsync(
            reservationId,
            request,
            cancellationToken);

        return HandleResult(result);
    }

    // REFUND DEPOSIT

    [HttpPost("{reservationId:guid}/refund")]
    public async Task<IActionResult> Refund(
        Guid reservationId,
        DepositTransactionDto request,
        CancellationToken cancellationToken)
    {
        var result = await _depositService.RefundAsync(
            reservationId,
            request,
            cancellationToken);

        return HandleResult(result);
    }

    // APPLY DEPOSIT TO INVOICE

    [HttpPost("{reservationId:guid}/apply")]
    public async Task<IActionResult> Apply(
        Guid reservationId,
        DepositTransactionDto request,
        CancellationToken cancellationToken)
    {
        var result = await _depositService.ApplyAsync(
            reservationId,
            request,
            cancellationToken);

        return HandleResult(result);
    }

    // GET DEPOSIT SUMMARY

    [HttpGet("{reservationId:guid}")]
    public async Task<IActionResult> GetSummary(
        Guid reservationId,
        CancellationToken cancellationToken)
    {
        var summary = await _depositService.GetSummaryAsync(
            reservationId,
            cancellationToken);

        if (summary == null)
        {
            return NotFound(new
            {
                message = "Reservation not found."
            });
        }

        return Ok(summary);
    }

    // HANDLE OPERATION RESULT

    private IActionResult HandleResult(
        PaymentResult result)
    {
        return result.Status switch
        {
            PaymentOperationStatus.Success =>
                CreatedAtAction(
                    "GetById",
                    "Payments",
                    new { id = result.Payment!.Id },
                    result.Payment),

            PaymentOperationStatus.AlreadyRecorded =>
                Ok(result.Payment),

            PaymentOperationStatus.ReservationNotFound =>
                NotFound(new
                {
                    message = "Reservation not found."
                }),

            PaymentOperationStatus.InvalidRequest =>
                BadRequest(new
                {
                    message = result.Message
                }),

            PaymentOperationStatus.InvoiceNotFound or
            PaymentOperationStatus.InvalidReservationStatus or
            PaymentOperationStatus.DepositLimitExceeded or
            PaymentOperationStatus.InsufficientDeposit or
            PaymentOperationStatus.Overpayment or
            PaymentOperationStatus.Conflict =>
                Conflict(new
                {
                    message = result.Message
                }),

            PaymentOperationStatus.Unauthorized =>
                Unauthorized(),

            _ => StatusCode(500)
        };
    }
}