using System;
using System.Collections.Generic;
using System.Text;
namespace RentHub.Application.DTOs.Invoices;

public record InvoiceResult(
    InvoiceOperationStatus Status,
    InvoiceDto? Invoice = null,
    string? Message = null
);