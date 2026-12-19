using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using RentHub.Domain.Common;
using RentHub.Domain.Enums;

namespace RentHub.Domain.Entities;

public class Asset : BaseEntity
{
    public Guid OrganizationId { get; set; }

    public Guid BranchId { get; set; }

    public Guid CategoryId { get; set; }

    [Required]
    [MaxLength(50)]
    public string AssetCode { get; set; } = string.Empty;

    [Required]
    [MaxLength(150)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? Description { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal DailyRate { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal SecurityDeposit { get; set; }

    public AssetStatus Status { get; set; } = AssetStatus.Active;

    [ForeignKey(nameof(OrganizationId))]
    public Organization Organization { get; set; } = null!;

    public Branch Branch { get; set; } = null!;

    public Category Category { get; set; } = null!;
    [MaxLength(100)]
    public string? Brand { get; set; }

    [MaxLength(100)]
    public string? Model { get; set; }

    [MaxLength(100)]
    public string? SerialNumber { get; set; }

    public AssetCondition Condition { get; set; }
        = AssetCondition.Unknown;

    [Column(TypeName = "date")]
    public DateOnly? PurchaseDate { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal? PurchasePrice { get; set; }
    public ICollection<AssetImage> Images { get; set; }
    = new List<AssetImage>();

}