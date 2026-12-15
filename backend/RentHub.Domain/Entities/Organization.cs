using System.ComponentModel.DataAnnotations;
using RentHub.Domain.Common;

namespace RentHub.Domain.Entities;

public class Organization : BaseEntity
{
    [Required]
    [MaxLength(150)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(254)]
    public string Email { get; set; } = string.Empty;

    [MaxLength(30)]
    public string Phone { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;
}