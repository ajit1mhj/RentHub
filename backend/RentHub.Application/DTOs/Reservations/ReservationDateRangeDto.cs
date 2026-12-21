using System;
using System.Collections.Generic;
using System.Text;
using System.ComponentModel.DataAnnotations;
using RentHub.Application.Common;

namespace RentHub.Application.DTOs.Reservations;

public abstract class ReservationDateRangeDto
    : IValidatableObject
{
    [Required]
    public DateOnly? StartDate { get; set; }

    [Required]
    public DateOnly? EndDate { get; set; }

    public virtual IEnumerable<ValidationResult> Validate(
        ValidationContext validationContext)
    {
        var error = ReservationRules.ValidateDateRange(
            StartDate,
            EndDate);

        if (error != null)
        {
            yield return new ValidationResult(
                error,
                new[]
                {
                    nameof(StartDate),
                    nameof(EndDate)
                });
        }
    }
}