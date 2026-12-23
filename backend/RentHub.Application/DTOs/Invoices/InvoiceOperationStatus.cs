using System;
using System.Collections.Generic;
using System.Text;
namespace RentHub.Application.DTOs.Invoices;

public enum InvoiceOperationStatus
{
    Success,
    InvalidRequest,
    ReservationNotFound,
    InvalidReservationStatus,
    AlreadyExists,
    Conflict,
    Unauthorized
}