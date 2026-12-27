using System;
using System.Collections.Generic;
using System.Text;
namespace RentHub.Application.DTOs.Maintenance;

public enum MaintenanceOperationStatus
{
    Success,
    InvalidRequest,
    AssetNotFound,
    AssetUnavailable,
    AlreadyExists,
    NotFound,
    InvalidStatus,
    Conflict,
    Unauthorized
}