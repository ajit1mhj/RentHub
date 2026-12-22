using System;
using System.Collections.Generic;
using System.Text;
using System.ComponentModel.DataAnnotations;
using RentHub.Application.Common;
using RentHub.Domain.Enums;

namespace RentHub.Application.DTOs.Reservations;

public class CheckoutReservationDto : IValidatableObject
{
    [Required]
    [MinLength(1)]
    [MaxLength(ReservationRules.MaxAssetsPerReservation)]
    public CheckoutItemDto[] Items { get; set; }
        = Array.Empty<CheckoutItemDto>();

    [MaxLength(1000)]
    public string? Notes { get; set; }

    public IEnumerable<ValidationResult> Validate(
        ValidationContext validationContext)
    {
        if (Items == null)
            yield break;

        if (Items.Any(x =>
            x == null || x.AssetId == Guid.Empty))
        {
            yield return new ValidationResult(
                "Invalid asset details.",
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

        if (Items.Any(x =>
            x.Condition == AssetCondition.Unknown))
        {
            yield return new ValidationResult(
                "Select the actual condition of each asset.",
                new[] { nameof(Items) });
        }
    }
}