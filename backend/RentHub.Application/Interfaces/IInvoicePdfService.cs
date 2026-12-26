using System;
using System.Collections.Generic;
using System.Text;
using RentHub.Application.DTOs.Invoices;

namespace RentHub.Application.Interfaces;

public interface IInvoicePdfService
{
    Task<InvoicePdfResult?> GenerateAsync(
        Guid invoiceId,
        CancellationToken cancellationToken = default);
}