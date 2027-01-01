using System;
using System.Collections.Generic;
using System.Text;
using RentHub.Application.Common;
using RentHub.Application.DTOs.Notifications;

namespace RentHub.Application.Interfaces;

public interface INotificationService
{
    Task<PagedResult<NotificationDto>?> GetAllAsync(
        NotificationQueryDto query,
        CancellationToken cancellationToken = default);

    Task<int?> GetUnreadCountAsync(
        CancellationToken cancellationToken = default);

    Task<bool?> UpdateReadStatusAsync(
        Guid id,
        bool isRead,
        CancellationToken cancellationToken = default);

    Task<int?> MarkAllAsReadAsync(
        CancellationToken cancellationToken = default);
}