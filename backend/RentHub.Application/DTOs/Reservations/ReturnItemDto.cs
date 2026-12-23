using System;
using System.Collections.Generic;
using System.Text;
using System.ComponentModel.DataAnnotations;
using RentHub.Domain.Enums;

namespace RentHub.Application.DTOs.Reservations;

public class ReturnItemDto : IValidatableObject
{
    public Guid AssetId { get; set; }

    [Required]
    [EnumDataType(typeof(AssetCondition))]
    public AssetCondition? Condition { get; set; }

    [Required]
    public bool? DamageReported { get; set; }

    [MaxLength(1000)]
    public string? DamageDescription { get; set; }

    [MaxLength(1000)]
    public string? Notes { get; set; }

    public IEnumerable<ValidationResult> Validate(
        ValidationContext validationContext)
    {
        if (AssetId == Guid.Empty)
        {
            yield return new ValidationResult(
                "Asset ID is required.",
                new[] { nameof(AssetId) });
        }

        if (Condition == AssetCondition.Unknown)
        {
            yield return new ValidationResult(
                "Select the actual return condition.",
                new[] { nameof(Condition) });
        }

        if (DamageReported == true &&
            string.IsNullOrWhiteSpace(DamageDescription))
        {
            yield return new ValidationResult(
                "Damage description is required.",
                new[] { nameof(DamageDescription) });
        }

        if (DamageReported == false &&
            !string.IsNullOrWhiteSpace(DamageDescription))
        {
            yield return new ValidationResult(
                "Damage description requires reported damage.",
                new[] { nameof(DamageDescription) });
        }
    }


}