using System;
using System.Collections.Generic;
using System.Text;
using RentHub.Application.DTOs.Maintenance;

namespace RentHub.Application.Interfaces;

public interface IMaintenanceService
{
    Task<MaintenanceResult> CreateAsync(
        CreateMaintenanceDto request,
        CancellationToken cancellationToken = default);

    Task<MaintenanceDto?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}