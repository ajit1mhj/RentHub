using System;
using System.Collections.Generic;
using System.Text;
using System.ComponentModel.DataAnnotations;
using RentHub.Domain.Enums;

namespace RentHub.Application.DTOs.Assets;

public class AssetQueryDto
{
    [MaxLength(150)]
    public string? Search { get; set; }

    public Guid? BranchId { get; set; }

    public Guid? CategoryId { get; set; }

    [EnumDataType(typeof(AssetStatus))]
    public AssetStatus? Status { get; set; }

    [Range(1, 1000000)]
    public int Page { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 10;
    [EnumDataType(typeof(AssetCondition))]
    public AssetCondition? Condition { get; set; }
}