using System;
using System.Collections.Generic;
using System.Text;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using RentHub.Domain.Common;
using RentHub.Domain.Enums;

namespace RentHub.Domain.Entities;

public class Reservation : BaseEntity
{
    public Guid OrganizationId { get; set; }

    public Guid CustomerId { get; set; }

    [Required]
    [MaxLength(50)]
    public string ReservationCode { get; set; } = string.Empty;

    [Column(TypeName = "date")]
    public DateOnly StartDate { get; set; }

    [Column(TypeName = "date")]
    public DateOnly EndDate { get; set; }

    public ReservationStatus Status { get; set; }
        = ReservationStatus.Confirmed;

    [Column(TypeName = "decimal(18,2)")]
    public decimal TotalRentalAmount { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal TotalSecurityDeposit { get; set; }

    [MaxLength(1000)]
    public string? Notes { get; set; }

    [Timestamp]
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    // Navigation properties

    public Organization Organization { get; set; } = null!;

    public Customer Customer { get; set; } = null!;

    public ICollection<ReservationItem> Items { get; set; }
        = new List<ReservationItem>();
    public DateTimeOffset? CheckedOutAtUtc { get; set; }

    public Guid? CheckedOutByUserId { get; set; }

    [MaxLength(1000)]
    public string? CheckoutNotes { get; set; }
    public DateTimeOffset? ReturnedAtUtc { get; set; }

    public Guid? ReturnedByUserId { get; set; }

    [MaxLength(1000)]
    public string? ReturnNotes { get; set; }

    public int? LateDays { get; set; }
    
}