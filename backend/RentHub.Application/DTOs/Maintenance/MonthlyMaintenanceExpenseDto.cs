using System;
using System.Collections.Generic;
using System.Text;
namespace RentHub.Application.DTOs.Maintenance;

public record MonthlyMaintenanceExpenseDto(
    int Month,
    string MonthName,
    int CompletedJobs,
    int FailedInspections,
    decimal TotalCost
);