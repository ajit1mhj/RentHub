using RentHub.Application.Common;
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

    Task<MaintenanceResult> StartAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<MaintenanceResult> CompleteAsync(
        Guid id,
        CompleteMaintenanceDto request,
        CancellationToken cancellationToken = default);

    Task<MaintenanceResult> CancelAsync(
        Guid id,
        CancelMaintenanceDto request,
        CancellationToken cancellationToken = default);

    Task<PagedResult<MaintenanceListItemDto>> GetAllAsync(
    MaintenanceQueryDto query,
    CancellationToken cancellationToken = default);
    Task<MaintenanceStatsDto?> GetStatsAsync(
    MaintenanceStatsQueryDto query,
    CancellationToken cancellationToken = default);
}