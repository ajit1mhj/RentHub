using System;
using System.Collections.Generic;
using System.Text;
namespace RentHub.Application.DTOs.Invoices;

public record InvoiceDto(
    Guid Id,
    Guid OrganizationId,
    Guid ReservationId,
    string ReservationCode,
    string CustomerName,
    string InvoiceNumber,
    decimal RentalAmount,
    decimal LateFee,
    decimal DamageFee,
    decimal TotalAmount,
    decimal RequiredSecurityDeposit,
    string? DamageFeeReason,
    string? Notes,
    DateTimeOffset IssuedAtUtc,
    Guid IssuedByUserId
);