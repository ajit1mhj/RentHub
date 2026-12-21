using System;
using System.Collections.Generic;
using System.Text;
using System.ComponentModel.DataAnnotations;
using RentHub.Application.Common;

namespace RentHub.Application.DTOs.Reservations;

public class CreateReservationDto : ReservationDateRangeDto
{
    public Guid CustomerId { get; set; }

    [Required]
    [MinLength(1)]
    [MaxLength(ReservationRules.MaxAssetsPerReservation)]
    public Guid[] AssetIds { get; set; }
        = Array.Empty<Guid>();

    [MaxLength(1000)]
    public string? Notes { get; set; }

    public override IEnumerable<ValidationResult> Validate(
        ValidationContext validationContext)
    {
        foreach (var result in base.Validate(validationContext))
        {
            yield return result;
        }

        if (CustomerId == Guid.Empty)
        {
            yield return new ValidationResult(
                "Customer is required.",
                new[] { nameof(CustomerId) });
        }

        if (AssetIds != null)
        {
            if (AssetIds.Any(x => x == Guid.Empty))
            {
                yield return new ValidationResult(
                    "Invalid asset ID.",
                    new[] { nameof(AssetIds) });
            }

            if (AssetIds.Distinct().Count() != AssetIds.Length)
            {
                yield return new ValidationResult(
                    "Duplicate assets are not allowed.",
                    new[] { nameof(AssetIds) });
            }
        }
    }
}