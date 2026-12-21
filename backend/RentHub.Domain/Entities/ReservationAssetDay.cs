using System;
using System.Collections.Generic;
using System.Text;
using System.ComponentModel.DataAnnotations.Schema;

namespace RentHub.Domain.Entities;

public class ReservationAssetDay
{
    public Guid OrganizationId { get; set; }

    public Guid ReservationId { get; set; }

    public Guid AssetId { get; set; }

    [Column(TypeName = "date")]
    public DateOnly RentalDate { get; set; }

    public ReservationItem ReservationItem { get; set; } = null!;
}