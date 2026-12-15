using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using RentHub.Domain.Common;

namespace RentHub.Domain.Entities;

public class Branch : BaseEntity
{
    public Guid OrganizationId { get; set; }

    [Required]
    [MaxLength(150)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(300)]
    public string Address { get; set; } = string.Empty;

    [MaxLength(30)]
    public string Phone { get; set; } = string.Empty;

    [ForeignKey(nameof(OrganizationId))]
    public Organization Organization { get; set; } = null!;
}