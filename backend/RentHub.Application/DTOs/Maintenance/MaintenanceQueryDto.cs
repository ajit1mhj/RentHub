using System;
using System.Collections.Generic;
using System.Text;
using System.ComponentModel.DataAnnotations;
using RentHub.Domain.Enums;

namespace RentHub.Application.DTOs.Maintenance;

public class MaintenanceQueryDto
{
    [MaxLength(200)]
    public string? Search { get; set; }

    public Guid? AssetId { get; set; }

    [EnumDataType(typeof(MaintenanceStatus))]
    public MaintenanceStatus? Status { get; set; }

    [EnumDataType(typeof(MaintenanceType))]
    public MaintenanceType? Type { get; set; }

    public bool OverdueOnly { get; set; }

    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 20;
}