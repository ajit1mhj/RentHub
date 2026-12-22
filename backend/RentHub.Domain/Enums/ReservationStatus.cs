using System;
using System.Collections.Generic;
using System.Text;
namespace RentHub.Domain.Enums;

public enum ReservationStatus
{
    Confirmed = 1,
    Cancelled = 2,
    CheckedOut = 3,
    Completed = 4
}
