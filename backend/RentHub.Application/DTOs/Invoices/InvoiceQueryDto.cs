using System.ComponentModel.DataAnnotations;

namespace RentHub.Application.DTOs.Invoices;

public class InvoiceQueryDto
{
    [MaxLength(200)]
    public string? Search { get; set; }

    [EnumDataType(typeof(InvoicePaymentStatus))]
    public InvoicePaymentStatus? Status { get; set; }

    public Guid? CustomerId { get; set; }

    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 20;
}