using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.EntityFrameworkCore;
using RentHub.Application.Common;
using RentHub.Application.DTOs.Notifications;
using RentHub.Application.Interfaces;
using RentHub.Domain.Entities;
using RentHub.Infrastructure.Data;

namespace RentHub.Infrastructure.Services;

public class NotificationService : INotificationService
{
    private readonly RentHubDbContext _context;
    private readonly ICurrentTenant _currentTenant;

    public NotificationService(
        RentHubDbContext context,
        ICurrentTenant currentTenant)
    {
        _context = context;
        _currentTenant = currentTenant;
    }

    // Retrieve notifications belonging to current user

    private IQueryable<Notification>? CurrentNotifications()
    {
        var organizationId = _currentTenant.OrganizationId;
        var userId = _currentTenant.UserId;

        if (organizationId == null ||
            userId == null ||
            organizationId == Guid.Empty ||
            userId == Guid.Empty)
        {
            return null;
        }

        return _context.Notifications.Where(x =>
            x.OrganizationId == organizationId.Value &&
            x.RecipientUserId == userId.Value);
    }

    // GET ALL NOTIFICATIONS

    public async Task<PagedResult<NotificationDto>?> GetAllAsync(
        NotificationQueryDto query,
        CancellationToken cancellationToken = default)
    {
        var notifications = CurrentNotifications();

        if (notifications == null)
        {
            return null;
        }

        notifications = notifications.AsNoTracking();

        // Filter by read status

        if (query.IsRead.HasValue)
        {
            notifications = notifications.Where(x =>
                (x.ReadAtUtc != null) == query.IsRead.Value);
        }

        // Filter by notification type

        if (query.Type.HasValue)
        {
            notifications = notifications.Where(x =>
                x.Type == query.Type.Value);
        }

        // Pagination

        var page = Math.Max(query.Page, 1);

        var pageSize = Math.Clamp(
            query.PageSize, 1, 100);

        var totalCount = await notifications.CountAsync(
            cancellationToken);

        var offset = (long)(page - 1) * pageSize;

        if (offset >= totalCount)
        {
            return new PagedResult<NotificationDto>(
                Array.Empty<NotificationDto>(),
                page,
                pageSize,
                totalCount);
        }

        var items = await notifications
            .OrderByDescending(x => x.CreatedAtUtc)
            .ThenBy(x => x.Id)
            .Skip((int)offset)
            .Take(pageSize)
            .Select(x => new NotificationDto(
                x.Id,
                x.Type,
                x.Title,
                x.Message,
                x.EntityType,
                x.EntityId,
                x.CreatedAtUtc,
                x.ReadAtUtc))
            .ToListAsync(cancellationToken);

        return new PagedResult<NotificationDto>(
            items,
            page,
            pageSize,
            totalCount);
    }

    // GET UNREAD COUNT

    public async Task<int?> GetUnreadCountAsync(
        CancellationToken cancellationToken = default)
    {
        var notifications = CurrentNotifications();

        if (notifications == null)
        {
            return null;
        }

        return await notifications.CountAsync(
            x => x.ReadAtUtc == null,
            cancellationToken);
    }

    // UPDATE READ STATUS

    public async Task<bool?> UpdateReadStatusAsync(
        Guid id,
        bool isRead,
        CancellationToken cancellationToken = default)
    {
        var notifications = CurrentNotifications();

        if (notifications == null)
        {
            return null;
        }

        notifications = notifications.Where(x =>
            x.Id == id);

        int affectedRows;

        if (isRead)
        {
            var now =
                (DateTimeOffset?)DateTimeOffset.UtcNow;

            affectedRows = await notifications
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(
                        x => x.ReadAtUtc,
                        x => x.ReadAtUtc ?? now),
                    cancellationToken);
        }
        else
        {
            affectedRows = await notifications
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(
                        x => x.ReadAtUtc,
                        (DateTimeOffset?)null),
                    cancellationToken);
        }

        return affectedRows > 0;
    }

    // MARK ALL NOTIFICATIONS AS READ

    public async Task<int?> MarkAllAsReadAsync(
        CancellationToken cancellationToken = default)
    {
        var notifications = CurrentNotifications();

        if (notifications == null)
        {
            return null;
        }

        var now =
            (DateTimeOffset?)DateTimeOffset.UtcNow;

        return await notifications
            .Where(x => x.ReadAtUtc == null)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(
                    x => x.ReadAtUtc,
                    now),
                cancellationToken);
    }
}