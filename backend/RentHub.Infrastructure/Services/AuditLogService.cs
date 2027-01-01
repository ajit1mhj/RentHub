using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.EntityFrameworkCore;
using RentHub.Application.Common;
using RentHub.Application.DTOs.AuditLogs;
using RentHub.Application.Interfaces;
using RentHub.Infrastructure.Data;

namespace RentHub.Infrastructure.Services;

public class AuditLogService : IAuditLogService
{
    private readonly RentHubDbContext _context;
    private readonly ICurrentTenant _currentTenant;

    public AuditLogService(
        RentHubDbContext context,
        ICurrentTenant currentTenant)
    {
        _context = context;
        _currentTenant = currentTenant;
    }

    // GET ALL AUDIT LOGS

    public async Task<PagedResult<AuditLogDto>?> GetAllAsync(
        AuditLogQueryDto query,
        CancellationToken cancellationToken = default)
    {
        var organizationId = _currentTenant.OrganizationId;

        if (organizationId == null ||
            _currentTenant.UserId == null)
        {
            return null;
        }

        // Retrieve tenant audit logs

        var tenantLogs = _context.AuditLogs
            .AsNoTracking()
            .Where(x =>
                x.OrganizationId == organizationId.Value);
        // ASSET ACTIVITY TIMELINE

        if (query.TimelineAssetId.HasValue)
        {
            var assetId = query.TimelineAssetId.Value;

            // Find reservations associated with the asset

            var reservationIds = _context.ReservationItems
                .AsNoTracking()
                .Where(x =>
                    x.OrganizationId == organizationId.Value &&
                    x.AssetId == assetId)
                .Select(x => x.ReservationId)
                .Concat(
                    tenantLogs
                        .Where(x =>
                            x.RelatedAssetId == assetId &&
                            x.RelatedReservationId.HasValue)
                        .Select(x =>
                            x.RelatedReservationId!.Value));

            tenantLogs = tenantLogs.Where(x =>

                // Directly related activities

                x.RelatedAssetId == assetId ||

                // Original asset audit records

                (x.EntityType == "Asset" &&
                 x.EntityId == assetId) ||

                // Associated reservation activities

                (x.EntityType == "Reservation" &&
                 reservationIds.Contains(x.EntityId)));
        }

        // RESERVATION ACTIVITY TIMELINE

        if (query.TimelineReservationId.HasValue)
        {
            var reservationId =
                query.TimelineReservationId.Value;

            tenantLogs = tenantLogs.Where(x =>

                x.RelatedReservationId == reservationId ||

                (x.EntityType == "Reservation" &&
                 x.EntityId == reservationId));
        }

        // CUSTOMER ACTIVITY TIMELINE

        if (query.TimelineCustomerId.HasValue)
        {
            var customerId = query.TimelineCustomerId.Value;

            // Find current and historically linked reservations

            var reservationIds = _context.Reservations
                .AsNoTracking()
                .Where(x =>
                    x.OrganizationId == organizationId.Value &&
                    x.CustomerId == customerId)
                .Select(x => x.Id)
                .Concat(
                    tenantLogs
                        .Where(x =>
                            x.RelatedCustomerId == customerId &&
                            x.RelatedReservationId.HasValue)
                        .Select(x =>
                            x.RelatedReservationId!.Value));

            tenantLogs = tenantLogs.Where(x =>

                x.RelatedCustomerId == customerId ||

                (x.EntityType == "Customer" &&
                 x.EntityId == customerId) ||

                (x.EntityType == "Reservation" &&
                 reservationIds.Contains(x.EntityId)) ||

                (x.RelatedReservationId.HasValue &&
                 reservationIds.Contains(
                     x.RelatedReservationId.Value)));
        }
        // Retrieve users from current organization

        var tenantUsers = _context.Users
            .AsNoTracking()
            .Where(x =>
                x.OrganizationId == organizationId.Value);

        // LEFT JOIN audit logs with employee information

        var logs =
            from log in tenantLogs

            join user in tenantUsers
                on log.ActorUserId equals user.Id
                into users

            from user in users.DefaultIfEmpty()

            select new
            {
                Log = log,

                ActorName = user != null
                    ? user.FullName
                    : null
            };

        // Search

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();

            logs = logs.Where(x =>
                x.Log.EntityType.Contains(search) ||

                (x.ActorName != null &&
                 x.ActorName.Contains(search)) ||

                (x.Log.ChangedProperties != null &&
                 x.Log.ChangedProperties.Contains(search)) ||

                (x.Log.PreviousStatus != null &&
                 x.Log.PreviousStatus.Contains(search)) ||

                (x.Log.NewStatus != null &&
                 x.Log.NewStatus.Contains(search)));
        }

        // Filter by entity type

        if (!string.IsNullOrWhiteSpace(query.EntityType))
        {
            var entityType = query.EntityType.Trim();

            logs = logs.Where(x =>
                x.Log.EntityType == entityType);
        }

        // Filter by entity ID

        if (query.EntityId.HasValue)
        {
            logs = logs.Where(x =>
                x.Log.EntityId == query.EntityId.Value);
        }

        // Filter by employee

        if (query.ActorUserId.HasValue)
        {
            logs = logs.Where(x =>
                x.Log.ActorUserId ==
                    query.ActorUserId.Value);
        }

        // Filter by action

        if (query.Action.HasValue)
        {
            logs = logs.Where(x =>
                x.Log.Action == query.Action.Value);
        }

        // Filter by start date

        if (query.FromUtc.HasValue)
        {
            var from = query.FromUtc.Value.ToUniversalTime();

            logs = logs.Where(x =>
                x.Log.OccurredAtUtc >= from);
        }

        // Filter by end date

        if (query.ToUtc.HasValue)
        {
            var to = query.ToUtc.Value.ToUniversalTime();

            logs = logs.Where(x =>
                x.Log.OccurredAtUtc < to);
        }

        // Pagination

        var page = Math.Max(query.Page, 1);

        var pageSize = Math.Clamp(
            query.PageSize, 1, 100);

        var totalCount = await logs.CountAsync(
            cancellationToken);

        var offset = (long)(page - 1) * pageSize;

        if (offset >= totalCount)
        {
            return new PagedResult<AuditLogDto>(
                Array.Empty<AuditLogDto>(),
                page,
                pageSize,
                totalCount);
        }

        // Retrieve latest logs first

        var items = await logs
            .OrderByDescending(x =>
                x.Log.OccurredAtUtc)
            .ThenBy(x => x.Log.Id)
            .Skip((int)offset)
            .Take(pageSize)
            .Select(x => new AuditLogDto(
                x.Log.Id,
                x.Log.OrganizationId,
                x.Log.ActorUserId,
                x.ActorName,
                x.Log.EntityType,
                x.Log.EntityId,
                x.Log.Action,
                x.Log.ChangedProperties,
                x.Log.PreviousStatus,
                x.Log.NewStatus,
                x.Log.OccurredAtUtc,
                x.Log.RelatedAssetId,
                x.Log.RelatedReservationId,
                x.Log.RelatedCustomerId
))
            .ToListAsync(cancellationToken);

        return new PagedResult<AuditLogDto>(
            items,
            page,
            pageSize,
            totalCount);
    }
}