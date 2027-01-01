using System;
using System.Collections.Generic;
using System.Text;
using RentHub.Domain.Enums;

namespace RentHub.Application.DTOs.Notifications;

public record NotificationDto(
    Guid Id,
    NotificationType Type,
    string Title,
    string Message,
    string? EntityType,
    Guid? EntityId,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? ReadAtUtc
)
{
    public bool IsRead => ReadAtUtc.HasValue;
}