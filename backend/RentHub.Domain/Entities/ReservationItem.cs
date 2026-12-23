using System;
using System.Collections.Generic;
using System.Text;
using System.ComponentModel.DataAnnotations.Schema;
using RentHub.Domain.Common;
using System.ComponentModel.DataAnnotations;
using RentHub.Domain.Enums;

namespace RentHub.Domain.Entities;

public class ReservationItem : BaseEntity
{
    public Guid OrganizationId { get; set; }

    public Guid ReservationId { get; set; }

    public Guid AssetId { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal DailyRate { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal SecurityDeposit { get; set; }

    // Navigation properties

    public Reservation Reservation { get; set; } = null!;

    public Asset Asset { get; set; } = null!;

    public ICollection<ReservationAssetDay> ReservedDays { get; set; }
        = new List<ReservationAssetDay>();
    public AssetCondition? CheckoutCondition { get; set; }

    [MaxLength(1000)]
    public string? CheckoutNotes { get; set; }

    public DateTimeOffset? CheckedOutAtUtc { get; set; }

    public DateTimeOffset? ReturnedAtUtc { get; set; }
    public AssetCondition? ReturnCondition { get; set; }

    [MaxLength(1000)]
    public string? ReturnNotes { get; set; }

    public bool? DamageReported { get; set; }

    [MaxLength(1000)]
    public string? DamageDescription { get; set; }
}