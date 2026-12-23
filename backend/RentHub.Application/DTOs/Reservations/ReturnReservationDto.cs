using System;
using System.Collections.Generic;
using System.Text;
using System.ComponentModel.DataAnnotations;
using RentHub.Application.Common;

namespace RentHub.Application.DTOs.Reservations;

public class ReturnReservationDto : IValidatableObject
{
    [Required]
    [MinLength(1)]
    [MaxLength(ReservationRules.MaxAssetsPerReservation)]
    public ReturnItemDto[] Items { get; set; }
        = Array.Empty<ReturnItemDto>();

    [MaxLength(1000)]
    public string? Notes { get; set; }

    public IEnumerable<ValidationResult> Validate(
        ValidationContext validationContext)
    {
        if (Items == null)
            yield break;

        if (Items.Any(x => x == null ||
            x.AssetId == Guid.Empty))
        {
            yield return new ValidationResult(
                "Invalid return items.",
                new[] { nameof(Items) });

            yield break;
        }

        if (Items.Select(x => x.AssetId)
            .Distinct().Count() != Items.Length)
        {
            yield return new ValidationResult(
                "Duplicate assets are not allowed.",
                new[] { nameof(Items) });
        }
    }
}