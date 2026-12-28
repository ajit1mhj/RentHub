using System;
using System.Collections.Generic;
using System.Text;
using System.ComponentModel.DataAnnotations;

namespace RentHub.Application.DTOs.Employees;

public class UpdateEmployeeRoleDto
{
    [Required]
    [MaxLength(30)]
    public string Role { get; set; } = string.Empty;
}