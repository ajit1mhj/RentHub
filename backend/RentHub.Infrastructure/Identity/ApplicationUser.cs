using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using RentHub.Domain.Entities;

namespace RentHub.Infrastructure.Identity;

public class ApplicationUser : IdentityUser<Guid>
{
    [Required]
    [MaxLength(150)]
    public string FullName { get; set; } = string.Empty;

    public Guid OrganizationId { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTimeOffset CreatedAtUtc { get; set; }
        = DateTimeOffset.UtcNow;

    [ForeignKey(nameof(OrganizationId))]
    public Organization Organization { get; set; } = null!;
    public Guid TokenVersion { get; set; } = Guid.NewGuid();
    public bool IsInvitationPending { get; set; } = false;
}