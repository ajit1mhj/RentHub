using RentHub.Application.Common;
using RentHub.Application.DTOs.Invoices;
using RentHub.Application.DTOs.Payments;

namespace RentHub.Application.Interfaces;

public interface IInvoiceService
{
    Task<InvoiceResult> CreateAsync(
        CreateInvoiceDto request,
        CancellationToken cancellationToken = default);

    Task<InvoiceDto?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<PagedResult<InvoiceBalanceDto>> GetAllAsync(
        InvoiceQueryDto query,
        CancellationToken cancellationToken = default);

    Task<InvoiceBalanceDto?> GetBalanceAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<PagedResult<PaymentDto>?> GetPaymentsAsync(
        Guid invoiceId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
}