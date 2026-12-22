using System;
using System.Collections.Generic;
using System.Text;
namespace RentHub.Application.DTOs.Reservations;

public record ReservationStatsDto(
    int Total,
    int Confirmed,
    int CheckedOut,
    int Completed,
    int Cancelled,
    int DueOrOverdue
);