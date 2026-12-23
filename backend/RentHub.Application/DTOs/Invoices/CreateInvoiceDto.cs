using System;
using System.Collections.Generic;
using System.Text;
using System.ComponentModel.DataAnnotations;

namespace RentHub.Application.DTOs.Invoices;

public class CreateInvoiceDto
{
    [Required]
    public Guid ReservationId { get; set; }

    public decimal DamageFee { get; set; }

    [MaxLength(1000)]
    public string? DamageFeeReason { get; set; }

    [MaxLength(1000)]
    public string? Notes { get; set; }
}