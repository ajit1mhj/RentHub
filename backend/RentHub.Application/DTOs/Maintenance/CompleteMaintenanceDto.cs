using System;
using System.Collections.Generic;
using System.Text;
using System.ComponentModel.DataAnnotations;
using RentHub.Domain.Enums;

namespace RentHub.Application.DTOs.Maintenance;

public class CompleteMaintenanceDto
{
    [Required]
    public decimal? ActualCost { get; set; }

    [Required]
    [EnumDataType(typeof(AssetCondition))]
    public AssetCondition? ResultCondition { get; set; }

    [Required]
    public bool? PassedInspection { get; set; }

    [Required]
    [MaxLength(1000)]
    public string ResolutionNotes { get; set; }
        = string.Empty;
}