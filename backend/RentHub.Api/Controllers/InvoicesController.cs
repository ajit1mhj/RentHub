using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RentHub.Application.Common;
using RentHub.Application.DTOs.Invoices;
using RentHub.Application.Interfaces;

namespace RentHub.Api.Controllers;

[ApiController]
[Route("api/invoices")]
[Authorize(Roles =
    AppRoles.Owner + "," +
    AppRoles.Manager + "," +
    AppRoles.Accountant)]
public class InvoicesController : ControllerBase
{
    private readonly IInvoiceService _invoiceService;
    private readonly IInvoicePdfService _invoicePdfService;

    public InvoicesController(
        IInvoiceService invoiceService,
        IInvoicePdfService invoicePdfService)
    {
        _invoiceService = invoiceService;
        _invoicePdfService = invoicePdfService;
    }
    // POST: api/invoices

    [HttpPost]
    public async Task<IActionResult> Create(
        CreateInvoiceDto request,
        CancellationToken cancellationToken)
    {
        var result = await _invoiceService.CreateAsync(
            request,
            cancellationToken);

        return result.Status switch
        {
            InvoiceOperationStatus.Success =>
                CreatedAtAction(
                    nameof(GetById),
                    new { id = result.Invoice!.Id },
                    result.Invoice),

            InvoiceOperationStatus.ReservationNotFound =>
                NotFound(new
                {
                    message = "Reservation not found."
                }),

            InvoiceOperationStatus.InvalidRequest =>
                BadRequest(new
                {
                    message = result.Message
                }),

            InvoiceOperationStatus.InvalidReservationStatus =>
                Conflict(new
                {
                    message = result.Message
                }),

            InvoiceOperationStatus.AlreadyExists =>
                Conflict(new
                {
                    message = result.Message
                }),

            InvoiceOperationStatus.Conflict =>
                Conflict(new
                {
                    message = result.Message
                }),

            InvoiceOperationStatus.Unauthorized =>
                Unauthorized(),

            _ => StatusCode(500)
        };
    }

    // GET: api/invoices/{id}

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var invoice = await _invoiceService.GetByIdAsync(
            id,
            cancellationToken);

        if (invoice == null)
        {
            return NotFound(new
            {
                message = "Invoice not found."
            });
        }

        return Ok(invoice);
    }
    // GET: api/invoices/{id}/pdf

    [HttpGet("{id:guid}/pdf")]
    [ResponseCache(
        NoStore = true,
        Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> DownloadPdf(
        Guid id,
        CancellationToken cancellationToken)
    {
        var result = await _invoicePdfService.GenerateAsync(
            id,
            cancellationToken);

        if (result == null)
        {
            return NotFound(new
            {
                message = "Invoice not found."
            });
        }

        return File(
            result.Content,
            "application/pdf",
            result.FileName);
    }
}