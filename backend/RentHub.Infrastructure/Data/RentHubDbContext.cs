using Microsoft.EntityFrameworkCore;
using RentHub.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using RentHub.Infrastructure.Identity;
namespace RentHub.Infrastructure.Data;

public class RentHubDbContext
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>
{
    public RentHubDbContext(
        DbContextOptions<RentHubDbContext> options)
        : base(options)
    {
    }

    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Asset> Assets => Set<Asset>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Category>()
            .HasIndex(x => new { x.OrganizationId, x.Name })
            .IsUnique();

        modelBuilder.Entity<Asset>()
            .HasIndex(x => new { x.OrganizationId, x.AssetCode })
            .IsUnique();

        modelBuilder.Entity<Asset>()
            .HasOne(x => x.Branch)
            .WithMany()
            .HasForeignKey(x => new { x.OrganizationId, x.BranchId })
            .HasPrincipalKey(x => new { x.OrganizationId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Asset>()
            .HasOne(x => x.Category)
            .WithMany()
            .HasForeignKey(x => new { x.OrganizationId, x.CategoryId })
            .HasPrincipalKey(x => new { x.OrganizationId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Branch>()
            .HasOne(x => x.Organization)
            .WithMany()
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Category>()
            .HasOne(x => x.Organization)
            .WithMany()
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Asset>()
            .HasOne(x => x.Organization)
            .WithMany()
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<ApplicationUser>()
    .HasOne(x => x.Organization)
    .WithMany()
    .HasForeignKey(x => x.OrganizationId)
    .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<ApplicationUser>()
            .HasIndex(x => x.NormalizedEmail)
            .IsUnique();
    }
}