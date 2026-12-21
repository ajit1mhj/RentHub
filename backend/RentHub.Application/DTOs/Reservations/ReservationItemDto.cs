using System;
using System.Collections.Generic;
using System.Text;
namespace RentHub.Application.DTOs.Reservations;

public record ReservationItemDto(
    Guid Id,
    Guid AssetId,
    string AssetCode,
    string AssetName,
    decimal DailyRate,
    decimal SecurityDeposit,
    decimal RentalAmount
);