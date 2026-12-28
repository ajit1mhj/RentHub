using System;
using System.Collections.Generic;
using System.Text;
namespace RentHub.Application.DTOs.Maintenance;

public record MaintenanceStatsDto(
    int Year,
    string Currency,
    int OpenJobs,
    int InProgressJobs,
    int OverdueJobs,
    int CompletedJobs,
    int CancelledJobs,
    int FailedInspections,
    decimal TotalCost,
    decimal AverageCost,
    IReadOnlyList<MonthlyMaintenanceExpenseDto> MonthlyExpenses,
    IReadOnlyList<AssetMaintenanceCostDto> TopAssets
);