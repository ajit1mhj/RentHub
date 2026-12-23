using RentHub.Domain.Enums;

namespace RentHub.Application.DTOs.Reservations;

public record ReservationItemDto(
    Guid Id,
    Guid AssetId,
    string AssetCode,
    string AssetName,
    decimal DailyRate,
    decimal SecurityDeposit,
    decimal RentalAmount,
    AssetCondition? CheckoutCondition,
    string? CheckoutNotes,
    DateTimeOffset? CheckedOutAtUtc,
    DateTimeOffset? ReturnedAtUtc,
    AssetCondition? ReturnCondition,
    string? ReturnNotes,
    bool? DamageReported,
    string? DamageDescription
);