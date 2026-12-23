using System;
using System.Collections.Generic;
using System.Text;
using System.ComponentModel.DataAnnotations;
using RentHub.Domain.Enums;

namespace RentHub.Application.DTOs.Payments;

public class CreatePaymentDto
{
    public Guid InvoiceId { get; set; }

    public Guid RequestId { get; set; }

    public decimal Amount { get; set; }

    public PaymentMethod Method { get; set; }

    [MaxLength(100)]
    public string? ReferenceNumber { get; set; }

    [MaxLength(1000)]
    public string? Notes { get; set; }
}