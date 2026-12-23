using System;
using System.Collections.Generic;
using System.Text;
using RentHub.Domain.Enums;

namespace RentHub.Application.DTOs.Payments;

public record PaymentDto(
    Guid Id,
    Guid OrganizationId,
    Guid ReservationId,
    Guid RequestId,
    PaymentKind Kind,
    PaymentMethod? Method,
    decimal Amount,
    string? ReferenceNumber,
    string? Notes,
    DateTimeOffset RecordedAtUtc,
    Guid RecordedByUserId
);