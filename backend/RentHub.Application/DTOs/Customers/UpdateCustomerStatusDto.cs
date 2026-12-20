using System;
using System.Collections.Generic;
using System.Text;
using System.ComponentModel.DataAnnotations;

namespace RentHub.Application.DTOs.Customers;

public class UpdateCustomerStatusDto
{
    [Required]
    public bool? IsActive { get; set; }
}