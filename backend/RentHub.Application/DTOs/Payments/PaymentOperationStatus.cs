using System;
using System.Collections.Generic;
using System.Text;
namespace RentHub.Application.DTOs.Payments;

public enum PaymentOperationStatus
{
    Success,
    AlreadyRecorded,
    InvalidRequest,
    InvoiceNotFound,
    Overpayment,
    Conflict,
    Unauthorized,
    ReservationNotFound,
    InvalidReservationStatus,
    DepositLimitExceeded,
    InsufficientDeposit
}