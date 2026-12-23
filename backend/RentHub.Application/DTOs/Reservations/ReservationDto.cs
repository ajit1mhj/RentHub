using System;
using System.Collections.Generic;
using System.Text;
using RentHub.Domain.Enums;

namespace RentHub.Application.DTOs.Reservations;

public record ReservationDto(
    Guid Id,
    Guid OrganizationId,
    Guid CustomerId,
    string CustomerName,
    string ReservationCode,
    DateOnly StartDate,
    DateOnly EndDate,
    int RentalDays,
    ReservationStatus Status,
    decimal TotalRentalAmount,
    decimal TotalSecurityDeposit,
    string? Notes,
    IReadOnlyList<ReservationItemDto> Items,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? CheckedOutAtUtc,
    Guid? CheckedOutByUserId,
    string? CheckoutNotes,
    DateTimeOffset? ReturnedAtUtc,
    Guid? ReturnedByUserId,
    string? ReturnNotes,
    int? LateDays
);