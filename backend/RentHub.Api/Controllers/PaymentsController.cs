using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RentHub.Application.Common;
using RentHub.Application.DTOs.Payments;
using RentHub.Application.Interfaces;

namespace RentHub.Api.Controllers;

[ApiController]
[Route("api/payments")]
[Authorize(Roles =
    AppRoles.Owner + "," +
    AppRoles.Manager + "," +
    AppRoles.Accountant)]
public class PaymentsController : ControllerBase
{
    private readonly IPaymentService _paymentService;

    public PaymentsController(
        IPaymentService paymentService)
    {
        _paymentService = paymentService;
    }

    // POST: api/payments

    [HttpPost]
    public async Task<IActionResult> Create(
        CreatePaymentDto request,
        CancellationToken cancellationToken)
    {
        var result = await _paymentService.CreateAsync(
            request,
            cancellationToken);

        return result.Status switch
        {
            PaymentOperationStatus.Success =>
                CreatedAtAction(
                    nameof(GetById),
                    new { id = result.Payment!.Id },
                    result.Payment),

            PaymentOperationStatus.AlreadyRecorded =>
                Ok(result.Payment),

            PaymentOperationStatus.InvoiceNotFound =>
                NotFound(new
                {
                    message = "Invoice not found."
                }),

            PaymentOperationStatus.InvalidRequest =>
                BadRequest(new
                {
                    message = result.Message
                }),

            PaymentOperationStatus.Overpayment =>
                Conflict(new
                {
                    message = result.Message
                }),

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

    // GET: api/payments/{id}

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var payment = await _paymentService.GetByIdAsync(
            id,
            cancellationToken);

        if (payment == null)
        {
            return NotFound(new
            {
                message = "Payment not found."
            });
        }

        return Ok(payment);
    }
}