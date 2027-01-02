using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using RentHub.Application.Common;
using RentHub.Application.Interfaces;
using RentHub.Domain.Enums;
using RentHub.Infrastructure.Data;

namespace RentHub.Infrastructure.Services;

public class OverdueRentalAlertService
    : IOverdueRentalAlertService
{
    private readonly RentHubDbContext _context;

    private readonly ILogger<OverdueRentalAlertService>
        _logger;

    private static readonly string[] RentalRecipientRoles =
    {
        AppRoles.Owner,
        AppRoles.Manager,
        AppRoles.Staff
    };

    private static readonly string[] MaintenanceRecipientRoles =
    {
        AppRoles.Owner,
        AppRoles.Manager
    };

    public OverdueRentalAlertService(
        RentHubDbContext context,
        ILogger<OverdueRentalAlertService> logger)
    {
        _context = context;
        _logger = logger;
    }

    // Internal reminder model

    private sealed record Reminder(
        NotificationType Type,
        string Title,
        string Message,
        string EntityType,
        Guid EntityId,
        string DeduplicationKey);

    // SCAN ACTIVE ORGANIZATIONS

    public async Task<int> RunAsync(
        DateOnly today,
        CancellationToken cancellationToken = default)
    {
        var organizationIds =
            await _context.Organizations
                .AsNoTracking()
                .Where(x => x.IsActive)
                .Select(x => x.Id)
                .ToListAsync(cancellationToken);

        var totalNotifications = 0;

        var tomorrow = today.AddDays(1);

        foreach (var organizationId in organizationIds)
        {
            cancellationToken
                .ThrowIfCancellationRequested();

            // Find upcoming and overdue returns

            var reservationIds =
                await _context.Reservations
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(x =>
                        x.OrganizationId == organizationId &&
                        x.Status == ReservationStatus.CheckedOut &&
                        x.EndDate <= tomorrow)
                    .Select(x => x.Id)
                    .ToListAsync(cancellationToken);

            foreach (var reservationId in reservationIds)
            {
                totalNotifications +=
                    await ProcessReminderAsync(
                        organizationId,
                        reservationId,
                        today,
                        isMaintenance: false,
                        cancellationToken: cancellationToken);
            }

            // Find due and overdue maintenance

            var maintenanceIds =
                await _context.MaintenanceRecords
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(x =>
                        x.OrganizationId == organizationId &&
                        x.ClosedAtUtc == null &&
                        (
                            x.Status == MaintenanceStatus.Open ||
                            x.Status == MaintenanceStatus.InProgress
                        ) &&
                        x.ExpectedCompletionDate <= today)
                    .Select(x => x.Id)
                    .ToListAsync(cancellationToken);

            foreach (var maintenanceId in maintenanceIds)
            {
                totalNotifications +=
                    await ProcessReminderAsync(
                        organizationId,
                        maintenanceId,
                        today,
                        isMaintenance: true,
                        cancellationToken: cancellationToken);
            }
        }

        return totalNotifications;
    }

    // BUILD RENTAL REMINDER

    private async Task<Reminder?> BuildRentalReminderAsync(
        Guid organizationId,
        Guid reservationId,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        var tomorrow = today.AddDays(1);

        var reservation =
            await _context.Reservations
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(x =>
                    x.OrganizationId == organizationId &&
                    x.Id == reservationId &&
                    x.Status == ReservationStatus.CheckedOut &&
                    x.EndDate <= tomorrow)
                .Select(x => new
                {
                    x.Id,
                    x.ReservationCode,
                    x.EndDate
                })
                .FirstOrDefaultAsync(cancellationToken);

        if (reservation == null)
        {
            return null;
        }

        // OVERDUE RENTAL

        if (reservation.EndDate < today)
        {
            var overdueDays =
                today.DayNumber -
                reservation.EndDate.DayNumber;

            return new Reminder(
                NotificationType.ReservationOverdue,

                "Overdue rental",

                $"Reservation {reservation.ReservationCode} " +
                $"is {overdueDays} day(s) overdue.",

                "Reservation",

                reservation.Id,

                $"reservation-overdue:{reservation.Id:N}"
            );
        }

        // RETURN DUE TODAY

        if (reservation.EndDate == today)
        {
            return new Reminder(
                NotificationType.ReservationDueToday,

                "Rental return due today",

                $"Reservation {reservation.ReservationCode} " +
                "must be returned today.",

                "Reservation",

                reservation.Id,

                $"reservation-due-today:" +
                $"{reservation.Id:N}:" +
                $"{reservation.EndDate:yyyyMMdd}"
            );
        }

        // RETURN DUE TOMORROW

        return new Reminder(
            NotificationType.ReservationDueTomorrow,

            "Upcoming rental return",

            $"Reservation {reservation.ReservationCode} " +
            "is due to be returned tomorrow.",

            "Reservation",

            reservation.Id,

            $"reservation-due-tomorrow:" +
            $"{reservation.Id:N}:" +
            $"{reservation.EndDate:yyyyMMdd}"
        );
    }

    // BUILD MAINTENANCE REMINDER

    private async Task<Reminder?> BuildMaintenanceReminderAsync(
        Guid organizationId,
        Guid maintenanceId,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        var maintenance =
            await _context.MaintenanceRecords
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(x =>
                    x.OrganizationId == organizationId &&
                    x.Id == maintenanceId &&
                    x.ClosedAtUtc == null &&
                    (
                        x.Status == MaintenanceStatus.Open ||
                        x.Status == MaintenanceStatus.InProgress
                    ) &&
                    x.ExpectedCompletionDate <= today)
                .Select(x => new
                {
                    x.Id,
                    x.MaintenanceCode,
                    x.ExpectedCompletionDate
                })
                .FirstOrDefaultAsync(cancellationToken);

        if (maintenance == null)
        {
            return null;
        }

        var expectedCompletionDate =
            (DateOnly?)maintenance.ExpectedCompletionDate;

        if (!expectedCompletionDate.HasValue)
        {
            return null;
        }

        var dueDate = expectedCompletionDate.Value;

        // OVERDUE MAINTENANCE

        if (dueDate < today)
        {
            var overdueDays =
                today.DayNumber -
                dueDate.DayNumber;

            return new Reminder(
                NotificationType.MaintenanceOverdue,

                "Maintenance overdue",

                $"Maintenance {maintenance.MaintenanceCode} " +
                $"is {overdueDays} day(s) overdue.",

                "AssetMaintenance",

                maintenance.Id,

                $"maintenance-overdue:" +
                $"{maintenance.Id:N}:{dueDate:yyyyMMdd}"
            );
        }

        // MAINTENANCE DUE TODAY

        return new Reminder(
            NotificationType.MaintenanceDueToday,

            "Maintenance due today",

            $"Maintenance {maintenance.MaintenanceCode} " +
            "is expected to be completed today.",

            "AssetMaintenance",

            maintenance.Id,

            $"maintenance-due-today:" +
            $"{maintenance.Id:N}:{dueDate:yyyyMMdd}"
        );
    }

    // PROCESS AND SAVE REMINDER

    private async Task<int> ProcessReminderAsync(
        Guid organizationId,
        Guid entityId,
        DateOnly today,
        bool isMaintenance,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable,
                    cancellationToken);

            // Verify organization

            var organizationActive =
                await _context.Organizations.AnyAsync(
                    x => x.Id == organizationId &&
                         x.IsActive,
                    cancellationToken);

            if (!organizationActive)
            {
                return 0;
            }

            // Build appropriate reminder

            var reminder = isMaintenance

                ? await BuildMaintenanceReminderAsync(
                    organizationId,
                    entityId,
                    today,
                    cancellationToken)

                : await BuildRentalReminderAsync(
                    organizationId,
                    entityId,
                    today,
                    cancellationToken);

            if (reminder == null)
            {
                return 0;
            }

            // Select recipient roles

            var recipientRoles = isMaintenance
                ? MaintenanceRecipientRoles
                : RentalRecipientRoles;

            // Find active recipients

            var recipientIds = await
                (
                    from user in _context.Users.AsNoTracking()

                    join userRole in _context.UserRoles
                        on user.Id equals userRole.UserId

                    join role in _context.Roles
                        on userRole.RoleId equals role.Id

                    where
                        user.OrganizationId == organizationId &&
                        user.IsActive &&
                        !user.IsInvitationPending &&
                        role.Name != null &&
                        recipientRoles.Contains(role.Name)

                    select user.Id
                )
                .Distinct()
                .ToListAsync(cancellationToken);

            if (recipientIds.Count == 0)
            {
                return 0;
            }

            // Find existing notifications

            var notifiedUsers =
                await _context.Notifications
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(x =>
                        x.OrganizationId == organizationId &&
                        x.DeduplicationKey ==
                            reminder.DeduplicationKey)
                    .Select(x => x.RecipientUserId)
                    .ToListAsync(cancellationToken);

            var notifiedUserSet =
                notifiedUsers.ToHashSet();

            // Exclude employees already notified

            var newRecipients = recipientIds
                .Where(x =>
                    !notifiedUserSet.Contains(x))
                .ToList();

            if (newRecipients.Count == 0)
            {
                return 0;
            }

            // Create notifications

            foreach (var recipientId in newRecipients)
            {
                _context.AddNotification(
                    organizationId,

                    recipientId,

                    reminder.Type,

                    reminder.Title,

                    reminder.Message,

                    reminder.EntityType,

                    reminder.EntityId,

                    reminder.DeduplicationKey);
            }

            await _context.SaveChangesAsync(
                cancellationToken);

            await transaction.CommitAsync(
                cancellationToken);

            return newRecipients.Count;
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException
            { Number: 2601 or 2627 or 1205 })
        {
            _logger.LogWarning(
                "Scheduled reminder database conflict.");

            return 0;
        }
        catch (SqlException ex)
            when (ex.Number is 2601 or 2627 or 1205)
        {
            _logger.LogWarning(
                "Scheduled reminder database conflict.");

            return 0;
        }
        finally
        {
            _context.ChangeTracker.Clear();
        }
    }
}