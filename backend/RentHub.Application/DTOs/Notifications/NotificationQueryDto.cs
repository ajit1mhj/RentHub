using System;
using System.Collections.Generic;
using System.Text;
using System.ComponentModel.DataAnnotations;
using RentHub.Domain.Enums;

namespace RentHub.Application.DTOs.Notifications;

public class NotificationQueryDto
{
    public bool? IsRead { get; set; }

    [EnumDataType(typeof(NotificationType))]
    public NotificationType? Type { get; set; }

    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 20;
}