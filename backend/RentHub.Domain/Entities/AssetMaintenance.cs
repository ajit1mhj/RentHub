using System;
using System.Collections.Generic;
using System.Text;
using System.ComponentModel.DataAnnotations;
using RentHub.Domain.Common;
using RentHub.Domain.Enums;

namespace RentHub.Domain.Entities;

public class AssetMaintenance : BaseEntity
{
    public Guid OrganizationId { get; set; }

    public Guid AssetId { get; set; }

    [Required]
    [MaxLength(50)]
    public string MaintenanceCode { get; set; }
        = string.Empty;

    public MaintenanceType Type { get; set; }

    public MaintenanceStatus Status { get; set; }
        = MaintenanceStatus.Open;

    [Required]
    [MaxLength(150)]
    public string Title { get; set; }
        = string.Empty;

    [Required]
    [MaxLength(1000)]
    public string Description { get; set; }
        = string.Empty;

    [MaxLength(150)]
    public string? VendorName { get; set; }

    public DateOnly? ExpectedCompletionDate { get; set; }

    // Asset status before maintenance

    public AssetStatus PreviousAssetStatus { get; set; }

    // Maintenance results

    public decimal? ActualCost { get; set; }

    public AssetCondition? ResultCondition { get; set; }

    [MaxLength(1000)]
    public string? ResolutionNotes { get; set; }

    // Employee and lifecycle tracking

    public Guid OpenedByUserId { get; set; }

    public DateTimeOffset? StartedAtUtc { get; set; }

    public Guid? StartedByUserId { get; set; }

    public DateTimeOffset? ClosedAtUtc { get; set; }

    public Guid? ClosedByUserId { get; set; }

    // Optimistic concurrency

    [Timestamp]
    public byte[] RowVersion { get; set; }
        = Array.Empty<byte>();

    // Navigation properties

    public Organization Organization { get; set; }
        = null!;

    public Asset Asset { get; set; }
        = null!;

    public bool? PassedInspection { get; set; }
}