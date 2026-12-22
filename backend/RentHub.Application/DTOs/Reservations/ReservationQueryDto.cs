using System;
using System.Collections.Generic;
using System.Text;
using System.ComponentModel.DataAnnotations;
using RentHub.Domain.Enums;

namespace RentHub.Application.DTOs.Reservations;

public class ReservationQueryDto : IValidatableObject
{
    [MaxLength(150)]
    public string? Search { get; set; }

    public Guid? CustomerId { get; set; }

    [EnumDataType(typeof(ReservationStatus))]
    public ReservationStatus? Status { get; set; }

    public DateOnly? FromDate { get; set; }

    public DateOnly? ToDate { get; set; }

    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 10;

    public IEnumerable<ValidationResult> Validate(
        ValidationContext validationContext)
    {
        if (FromDate.HasValue &&
            ToDate.HasValue &&
            ToDate.Value <= FromDate.Value)
        {
            yield return new ValidationResult(
                "To date must be after from date.",
                new[]
                {
                    nameof(FromDate),
                    nameof(ToDate)
                });
        }
    }
}