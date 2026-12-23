using System;
using System.Collections.Generic;
using System.Text;
using RentHub.Application.DTOs.Invoices;

namespace RentHub.Application.Interfaces;

public interface IInvoiceService
{
    Task<InvoiceResult> CreateAsync(
        CreateInvoiceDto request,
        CancellationToken cancellationToken = default);

    Task<InvoiceDto?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}