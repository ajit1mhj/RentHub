using System;
using System.Collections.Generic;
using System.Text;
using System.ComponentModel.DataAnnotations;
using RentHub.Domain.Enums;

namespace RentHub.Application.DTOs.AuditLogs;

public class AuditLogQueryDto : IValidatableObject
{
    [MaxLength(200)]
    public string? Search { get; set; }

    [MaxLength(100)]
    public string? EntityType { get; set; }

    public Guid? EntityId { get; set; }

    public Guid? ActorUserId { get; set; }

    [EnumDataType(typeof(AuditAction))]
    public AuditAction? Action { get; set; }

    public DateTimeOffset? FromUtc { get; set; }

    public DateTimeOffset? ToUtc { get; set; }

    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 20;
    public Guid? TimelineAssetId { get; set; }

    public Guid? TimelineReservationId { get; set; }

    public Guid? TimelineCustomerId { get; set; }
    public IEnumerable<ValidationResult> Validate(
        ValidationContext validationContext)
    {
        if (FromUtc.HasValue &&
            ToUtc.HasValue &&
            FromUtc.Value >= ToUtc.Value)
        {
            yield return new ValidationResult(
                "FromUtc must be earlier than ToUtc.",
                new[] { nameof(FromUtc), nameof(ToUtc) });
        }

        var timelineIds = new[]
{
    TimelineAssetId,
    TimelineReservationId,
    TimelineCustomerId
};

        if (timelineIds.Count(x => x.HasValue) > 1)
        {
            yield return new ValidationResult(
                "Only one timeline filter can be selected.");
        }
    }
}