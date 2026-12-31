using System;
using System.Collections.Generic;
using System.Text;
using RentHub.Application.Common;
using RentHub.Application.DTOs.AuditLogs;

namespace RentHub.Application.Interfaces;

public interface IAuditLogService
{
    Task<PagedResult<AuditLogDto>?> GetAllAsync(
        AuditLogQueryDto query,
        CancellationToken cancellationToken = default);
}