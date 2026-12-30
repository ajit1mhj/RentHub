using System;
using System.Collections.Generic;
using System.Text;
using System.ComponentModel.DataAnnotations;

namespace RentHub.Application.DTOs.Employees;

public class UpdateEmployeeStatusDto
{
    [Required]
    public bool? IsActive { get; set; }
}