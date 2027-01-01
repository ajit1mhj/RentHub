using System;
using System.Collections.Generic;
using System.Text;
using System.ComponentModel.DataAnnotations;

namespace RentHub.Application.DTOs.Notifications;

public class UpdateNotificationStatusDto
{
    [Required]
    public bool? IsRead { get; set; }
}