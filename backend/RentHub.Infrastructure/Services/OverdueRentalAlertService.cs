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
    private readonly ILogger<OverdueRentalAlertService> _logger;

    private static readonly string[] RecipientRoles =
    {
        AppRoles.Owner,
        AppRoles.Manager,
        AppRoles.Staff
    };

    public OverdueRentalAlertService(
        RentHubDbContext context,
        ILogger<OverdueRentalAlertService> logger)
    {
        _context = context;
        _logger = logger;
    }

    // SCAN ALL ACTIVE ORGANIZATIONS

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

        foreach (var organizationId in organizationIds)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // Find overdue reservations

            var reservationIds =
                await _context.Reservations
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(x =>
                        x.OrganizationId == organizationId &&
                        x.Status == ReservationStatus.CheckedOut &&
                        x.EndDate < today)
                    .Select(x => x.Id)
                    .ToListAsync(cancellationToken);

            foreach (var reservationId in reservationIds)
            {
                cancellationToken
                    .ThrowIfCancellationRequested();

                totalNotifications +=
                    await NotifyReservationAsync(
                        organizationId,
                        reservationId,
                        today,
                        cancellationToken);
            }
        }

        return totalNotifications;
    }

    // GENERATE NOTIFICATIONS FOR A RESERVATION

    private async Task<int> NotifyReservationAsync(
        Guid organizationId,
        Guid reservationId,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable,
                    cancellationToken);

            // Verify organization is still active

            var organizationActive =
                await _context.Organizations.AnyAsync(
                    x => x.Id == organizationId &&
                         x.IsActive,
                    cancellationToken);

            if (!organizationActive)
            {
                return 0;
            }

            // Recheck reservation before issuing notifications

            var reservation =
                await _context.Reservations
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(x =>
                        x.OrganizationId == organizationId &&
                        x.Id == reservationId &&
                        x.Status == ReservationStatus.CheckedOut &&
                        x.EndDate < today)
                    .Select(x => new
                    {
                        x.Id,
                        x.ReservationCode,
                        x.EndDate
                    })
                    .FirstOrDefaultAsync(cancellationToken);

            if (reservation == null)
            {
                return 0;
            }

            // Retrieve active employees with operational roles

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
                        RecipientRoles.Contains(role.Name)

                    select user.Id
                )
                .Distinct()
                .ToListAsync(cancellationToken);

            if (recipientIds.Count == 0)
            {
                return 0;
            }

            // Generate unique notification key

            var deduplicationKey =
                $"reservation-overdue:{reservation.Id:N}";

            // Retrieve employees who already received an alert

            var notifiedUsers =
                await _context.Notifications
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(x =>
                        x.OrganizationId == organizationId &&
                        x.DeduplicationKey == deduplicationKey)
                    .Select(x => x.RecipientUserId)
                    .ToListAsync(cancellationToken);

            var notifiedUserSet =
                notifiedUsers.ToHashSet();

            // Find recipients without existing notifications

            var newRecipients = recipientIds
                .Where(x =>
                    !notifiedUserSet.Contains(x))
                .ToList();

            if (newRecipients.Count == 0)
            {
                return 0;
            }

            // Calculate overdue days

            var overdueDays =
                today.DayNumber -
                reservation.EndDate.DayNumber;

            // Generate notifications

            foreach (var userId in newRecipients)
            {
                _context.AddNotification(
                    organizationId,
                    userId,
                    NotificationType.ReservationOverdue,
                    "Overdue rental",
                    $"Reservation {reservation.ReservationCode} " +
                    $"is {overdueDays} day(s) overdue. " +
                    $"Expected return date: " +
                    $"{reservation.EndDate:yyyy-MM-dd}.",
                    entityType: "Reservation",
                    entityId: reservation.Id,
                    deduplicationKey: deduplicationKey);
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
                "Overdue notification conflict. " +
                "The operation will be checked again.");

            return 0;
        }
        catch (SqlException ex)
            when (ex.Number is 2601 or 2627 or 1205)
        {
            _logger.LogWarning(
                "Overdue notification database conflict.");

            return 0;
        }
        finally
        {
            _context.ChangeTracker.Clear();
        }
    }
}