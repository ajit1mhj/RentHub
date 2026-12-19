using System;
using System.Collections.Generic;
using System.Text;
using RentHub.Domain.Enums;
using System.ComponentModel.DataAnnotations;

namespace RentHub.Application.DTOs.Assets;

public class SaveAssetDto : IValidatableObject
{
    public Guid BranchId { get; set; }

    public Guid CategoryId { get; set; }

    [Required]
    [MaxLength(50)]
    public string AssetCode { get; set; } = string.Empty;

    [Required]
    [MaxLength(150)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? Description { get; set; }

    [Range(typeof(decimal), "0.01", "9999999999999999.99")]
    public decimal DailyRate { get; set; }

    [Range(typeof(decimal), "0", "9999999999999999.99")]
    public decimal SecurityDeposit { get; set; }

    public IEnumerable<ValidationResult> Validate(
        ValidationContext validationContext)
    {
        if (decimal.Round(DailyRate, 2) != DailyRate)
        {
            yield return new ValidationResult(
                "Daily rate must have at most two decimal places.",
                new[] { nameof(DailyRate) });
        }

        if (decimal.Round(SecurityDeposit, 2) != SecurityDeposit)
        {
            yield return new ValidationResult(
                "Security deposit must have at most two decimal places.",
                new[] { nameof(SecurityDeposit) });
        }
        if (PurchasePrice.HasValue &&
    decimal.Round(PurchasePrice.Value, 2) != PurchasePrice.Value)
        {
            yield return new ValidationResult(
                "Purchase price must have at most two decimal places.",
                new[] { nameof(PurchasePrice) });
        }
    }
    [MaxLength(100)]
    public string? Brand { get; set; }

    [MaxLength(100)]
    public string? Model { get; set; }

    [MaxLength(100)]
    public string? SerialNumber { get; set; }

    [EnumDataType(typeof(AssetCondition))]
    public AssetCondition Condition { get; set; }
        = AssetCondition.Unknown;

    public DateOnly? PurchaseDate { get; set; }

    [Range(typeof(decimal), "0", "9999999999999999.99")]
    public decimal? PurchasePrice { get; set; }
}