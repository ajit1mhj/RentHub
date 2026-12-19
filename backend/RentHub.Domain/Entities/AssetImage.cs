using System;
using System.Collections.Generic;
using System.Text;

using System.ComponentModel.DataAnnotations;
using RentHub.Domain.Common;

namespace RentHub.Domain.Entities;

public class AssetImage : BaseEntity
{
    public Guid OrganizationId { get; set; }

    public Guid AssetId { get; set; }

    public Guid StorageKey { get; set; } = Guid.NewGuid();

    [Required]
    [MaxLength(50)]
    public string ContentType { get; set; } = string.Empty;

    public long FileSize { get; set; }

    public bool IsPrimary { get; set; }

    public int DisplayOrder { get; set; }

    public Asset Asset { get; set; } = null!;
}