using System;
using System.Collections.Generic;
using System.Text;
namespace RentHub.Application.Common;

public static class ReservationRules
{
    public const int MaxRentalDays = 90;

    public const int MaxAssetsPerReservation = 20;

    public static DateOnly Today()
    {
        // Nepal Standard Time (UTC +05:45)
        var localTime = DateTimeOffset.UtcNow
            .ToOffset(TimeSpan.FromMinutes(345));

        return DateOnly.FromDateTime(localTime.DateTime);
    }

    public static string? ValidateDateRange(
        DateOnly? startDate,
        DateOnly? endDate)
    {
        if (!startDate.HasValue || !endDate.HasValue)
            return "Start date and end date are required.";

        if (startDate.Value < Today())
            return "Start date cannot be in the past.";

        if (endDate.Value <= startDate.Value)
            return "End date must be after start date.";

        var days = endDate.Value.DayNumber
            - startDate.Value.DayNumber;

        if (days > MaxRentalDays)
            return $"Rental duration cannot exceed {MaxRentalDays} days.";

        return null;
    }
}