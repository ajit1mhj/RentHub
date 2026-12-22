using System;
using System.Collections.Generic;
using System.Text;
using System.ComponentModel.DataAnnotations;
using RentHub.Domain.Enums;

namespace RentHub.Application.DTOs.Reservations;

public class CheckoutItemDto
{
    public Guid AssetId { get; set; }

    [Required]
    [EnumDataType(typeof(AssetCondition))]
    public AssetCondition? Condition { get; set; }

    [MaxLength(1000)]
    public string? Notes { get; set; }
}