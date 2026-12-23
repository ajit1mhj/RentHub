using System;
using System.Collections.Generic;
using System.Text;
namespace RentHub.Application.DTOs.Deposits;

public record DepositSummaryDto(
    Guid ReservationId,
    decimal RequiredDeposit,
    decimal TotalReceived,
    decimal TotalRefunded,
    decimal TotalApplied,
    decimal DepositHeld
);