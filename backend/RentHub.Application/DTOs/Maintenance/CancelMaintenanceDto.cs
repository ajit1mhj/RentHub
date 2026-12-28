using System;
using System.Collections.Generic;
using System.Text;
using System.ComponentModel.DataAnnotations;

namespace RentHub.Application.DTOs.Maintenance;

public class CancelMaintenanceDto
{
    [Required]
    [MaxLength(1000)]
    public string Reason { get; set; }
        = string.Empty;
}