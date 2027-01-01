using System;
using System.Collections.Generic;
using System.Text;
using RentHub.Domain.Entities;
using RentHub.Domain.Enums;

namespace RentHub.Infrastructure.Data;

public partial class RentHubDbContext
{
    public void AddNotification(
        Guid organizationId,
        Guid recipientUserId,
        NotificationType type,
        string title,
        string message,
        string? entityType = null,
        Guid? entityId = null,
        string? deduplicationKey = null)
    {
        if (organizationId == Guid.Empty ||
            recipientUserId == Guid.Empty)
        {
            throw new ArgumentException(
                "Invalid notification recipient.");
        }

        if (!Enum.IsDefined(type) ||
            string.IsNullOrWhiteSpace(title) ||
            title.Length > 150 ||
            string.IsNullOrWhiteSpace(message) ||
            message.Length > 1000 ||
            entityType?.Length > 100 ||
            deduplicationKey?.Length > 160)
        {
            throw new ArgumentException(
                "Invalid notification details.");
        }

        Notifications.Add(new Notification
        {
            Id = Guid.NewGuid(),

            OrganizationId = organizationId,

            RecipientUserId = recipientUserId,

            Type = type,

            Title = title,

            Message = message,

            EntityType = entityType,

            EntityId = entityId,

            DeduplicationKey = deduplicationKey,

            CreatedAtUtc = DateTimeOffset.UtcNow
        });
    }
}