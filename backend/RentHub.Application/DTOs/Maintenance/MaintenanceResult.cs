using System;
using System.Collections.Generic;
using System.Text;
namespace RentHub.Application.DTOs.Maintenance;

public record MaintenanceResult(
    MaintenanceOperationStatus Status,
    MaintenanceDto? Maintenance = null,
    string? Message = null,
    int ConfirmedReservationCount = 0
);