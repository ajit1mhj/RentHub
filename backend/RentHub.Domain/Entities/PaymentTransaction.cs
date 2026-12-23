using System;
using System.Collections.Generic;
using System.Text;
using System.ComponentModel.DataAnnotations;
using RentHub.Domain.Common;
using RentHub.Domain.Enums;

namespace RentHub.Domain.Entities;

public class PaymentTransaction : BaseEntity
{
    public Guid OrganizationId { get; set; }

    public Guid ReservationId { get; set; }

    public Guid RequestId { get; set; }

    public PaymentKind Kind { get; set; }

    public PaymentMethod? Method { get; set; }

    public decimal Amount { get; set; }

    [MaxLength(100)]
    public string? ReferenceNumber { get; set; }

    [MaxLength(1000)]
    public string? Notes { get; set; }

    public DateTimeOffset RecordedAtUtc { get; set; }
        = DateTimeOffset.UtcNow;

    public Guid RecordedByUserId { get; set; }

    // Navigation properties

    public Organization Organization { get; set; } = null!;

    public Reservation Reservation { get; set; } = null!;
}