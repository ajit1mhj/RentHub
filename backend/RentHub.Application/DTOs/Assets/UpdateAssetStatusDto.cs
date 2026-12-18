using System;
using System.Collections.Generic;
using System.Text;
using System.ComponentModel.DataAnnotations;
using RentHub.Domain.Enums;

namespace RentHub.Application.DTOs.Assets;

public class UpdateAssetStatusDto
{
    [Required]
    [EnumDataType(typeof(AssetStatus))]
    public AssetStatus? Status { get; set; }
}