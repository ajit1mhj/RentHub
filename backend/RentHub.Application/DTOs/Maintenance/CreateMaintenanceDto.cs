using System;
using System.Collections.Generic;
using System.Text;
using System.ComponentModel.DataAnnotations;
using RentHub.Domain.Enums;

namespace RentHub.Application.DTOs.Maintenance;

public class CreateMaintenanceDto
{
    public Guid AssetId { get; set; }

    [EnumDataType(typeof(MaintenanceType))]
    public MaintenanceType Type { get; set; }

    [Required]
    [MaxLength(150)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [MaxLength(1000)]
    public string Description { get; set; } = string.Empty;

    [MaxLength(150)]
    public string? VendorName { get; set; }

    public DateOnly? ExpectedCompletionDate { get; set; }
}