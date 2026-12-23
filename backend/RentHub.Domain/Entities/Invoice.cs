using System;
using System.Collections.Generic;
using System.Text;
using System.ComponentModel.DataAnnotations;
using RentHub.Domain.Common;

namespace RentHub.Domain.Entities;

public class Invoice : BaseEntity
{
    public Guid OrganizationId { get; set; }

    public Guid ReservationId { get; set; }

    [Required]
    [MaxLength(50)]
    public string InvoiceNumber { get; set; } = string.Empty;

    public decimal RentalAmount { get; set; }

    public decimal LateFee { get; set; }

    public decimal DamageFee { get; set; }

    public decimal TotalAmount { get; set; }

    [MaxLength(1000)]
    public string? DamageFeeReason { get; set; }

    [MaxLength(1000)]
    public string? Notes { get; set; }

    public DateTimeOffset IssuedAtUtc { get; set; }
        = DateTimeOffset.UtcNow;

    public Guid IssuedByUserId { get; set; }

    // Navigation properties

    public Organization Organization { get; set; } = null!;

    public Reservation Reservation { get; set; } = null!;
}