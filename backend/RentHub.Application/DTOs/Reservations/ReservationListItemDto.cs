using System;
using System.Collections.Generic;
using System.Text;
using RentHub.Domain.Enums;

namespace RentHub.Application.DTOs.Reservations;

public record ReservationListItemDto(
    Guid Id,
    Guid CustomerId,
    string CustomerName,
    string ReservationCode,
    DateOnly StartDate,
    DateOnly EndDate,
    ReservationStatus Status,
    int AssetCount,
    decimal TotalRentalAmount,
    decimal TotalSecurityDeposit,
    DateTimeOffset CreatedAtUtc
);