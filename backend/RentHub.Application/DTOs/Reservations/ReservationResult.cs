using System;
using System.Collections.Generic;
using System.Text;
namespace RentHub.Application.DTOs.Reservations;

public enum ReservationOperationStatus
{
    Success,
    InvalidRequest,
    CustomerNotFound,
    InactiveCustomer,
    AssetNotFound,
    AssetUnavailable,
    Conflict,
    NotFound,
    InvalidStatus
}

public record ReservationResult(
    ReservationOperationStatus Status,
    ReservationDto? Reservation = null,
    string? Message = null
);
