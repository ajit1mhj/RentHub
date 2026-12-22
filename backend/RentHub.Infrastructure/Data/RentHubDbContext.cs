using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using RentHub.Domain.Entities;
using RentHub.Infrastructure.Identity;
using RentHub.Application.Interfaces;

namespace RentHub.Infrastructure.Data;

public class RentHubDbContext
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>
{
    private readonly ICurrentTenant _currentTenant;

    private Guid? CurrentOrganizationId =>
        _currentTenant.OrganizationId;

    // Constructor
    public RentHubDbContext(
        DbContextOptions<RentHubDbContext> options,
        ICurrentTenant currentTenant)
        : base(options)
    {
        _currentTenant = currentTenant;
    }

    // Database tables
    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Asset> Assets => Set<Asset>();
    public DbSet<AssetImage> AssetImages => Set<AssetImage>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Reservation> Reservations
    => Set<Reservation>();

    public DbSet<ReservationItem> ReservationItems
        => Set<ReservationItem>();

    public DbSet<ReservationAssetDay> ReservationAssetDays
        => Set<ReservationAssetDay>();
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Unique indexes
        modelBuilder.Entity<Category>()
            .HasIndex(x => new { x.OrganizationId, x.Name })
            .IsUnique();

        modelBuilder.Entity<Asset>()
            .HasIndex(x => new { x.OrganizationId, x.AssetCode })
            .IsUnique();

        // Asset and Branch relationship
        modelBuilder.Entity<Asset>()
            .HasOne(x => x.Branch)
            .WithMany()
            .HasForeignKey(x => new
            {
                x.OrganizationId,
                x.BranchId
            })
            .HasPrincipalKey(x => new
            {
                x.OrganizationId,
                x.Id
            })
            .OnDelete(DeleteBehavior.Restrict);

        // Asset and Category relationship
        modelBuilder.Entity<Asset>()
            .HasOne(x => x.Category)
            .WithMany()
            .HasForeignKey(x => new
            {
                x.OrganizationId,
                x.CategoryId
            })
            .HasPrincipalKey(x => new
            {
                x.OrganizationId,
                x.Id
            })
            .OnDelete(DeleteBehavior.Restrict);

        // Branch and Organization relationship
        modelBuilder.Entity<Branch>()
            .HasOne(x => x.Organization)
            .WithMany()
            .HasForeignKey(x => x.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);

        // Category and Organization relationship
        modelBuilder.Entity<Category>()
            .HasOne(x => x.Organization)
            .WithMany()
            .HasForeignKey(x => x.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);

        // Asset and Organization relationship
        modelBuilder.Entity<Asset>()
            .HasOne(x => x.Organization)
            .WithMany()
            .HasForeignKey(x => x.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);

        // ApplicationUser and Organization relationship
        modelBuilder.Entity<ApplicationUser>()
            .HasOne(x => x.Organization)
            .WithMany()
            .HasForeignKey(x => x.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);

        // Unique user email
        modelBuilder.Entity<ApplicationUser>()
            .HasIndex(x => x.NormalizedEmail)
            .IsUnique();

        // Global query filters for tenant isolation
        modelBuilder.Entity<Branch>()
            .HasQueryFilter(x =>
                x.OrganizationId == CurrentOrganizationId);

        modelBuilder.Entity<Category>()
            .HasQueryFilter(x =>
                x.OrganizationId == CurrentOrganizationId);

        modelBuilder.Entity<Asset>()
            .HasQueryFilter(x =>
                x.OrganizationId == CurrentOrganizationId);
        modelBuilder.Entity<AssetImage>()
    .HasOne(x => x.Asset)
    .WithMany(x => x.Images)
    .HasForeignKey(x => new
    {
        x.OrganizationId,
        x.AssetId
    })
    .HasPrincipalKey(x => new
    {
        x.OrganizationId,
        x.Id
    })
    .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<AssetImage>()
            .HasIndex(x => x.StorageKey)
            .IsUnique();

        modelBuilder.Entity<AssetImage>()
            .HasIndex(x => new
            {
                x.OrganizationId,
                x.AssetId,
                x.IsPrimary
            })
            .IsUnique()
            .HasFilter("[IsPrimary] = 1");

        modelBuilder.Entity<AssetImage>()
            .HasQueryFilter(x =>
                x.OrganizationId == CurrentOrganizationId);

        //Unique customer code
        modelBuilder.Entity<Customer>()
            .HasIndex(x => new
                {
                    x.OrganizationId,
                    x.CustomerCode
                    })
             .IsUnique();

        //Organization relationship
        modelBuilder.Entity<Customer>()
    .HasOne(x => x.Organization)
    .WithMany()
    .HasForeignKey(x => x.OrganizationId)
    .OnDelete(DeleteBehavior.Restrict);

        //Tenant isolation
        modelBuilder.Entity<Customer>()
    .HasQueryFilter(x =>
        x.OrganizationId == CurrentOrganizationId);

        //Customer search index
        modelBuilder.Entity<Customer>()
    .HasIndex(x => new
    {
        x.OrganizationId,
        x.Phone
    });

        modelBuilder.Entity<Reservation>()
    .HasIndex(x => new
    {
        x.OrganizationId,
        x.ReservationCode
    })
    .IsUnique();

        modelBuilder.Entity<Reservation>()
    .HasOne(x => x.Organization)
    .WithMany()
    .HasForeignKey(x => x.OrganizationId)
    .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Reservation>()
    .HasOne(x => x.Customer)
    .WithMany()
    .HasForeignKey(x => new
    {
        x.OrganizationId,
        x.CustomerId
    })
    .HasPrincipalKey(x => new
    {
        x.OrganizationId,
        x.Id
    })
    .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<ReservationItem>()
    .HasOne(x => x.Reservation)
    .WithMany(x => x.Items)
    .HasForeignKey(x => new
    {
        x.OrganizationId,
        x.ReservationId
    })
    .HasPrincipalKey(x => new
    {
        x.OrganizationId,
        x.Id
    })
    .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<ReservationItem>()
    .HasOne(x => x.Asset)
    .WithMany()
    .HasForeignKey(x => new
    {
        x.OrganizationId,
        x.AssetId
    })
    .HasPrincipalKey(x => new
    {
        x.OrganizationId,
        x.Id
    })
    .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<ReservationAssetDay>()
    .HasKey(x => new
    {
        x.OrganizationId,
        x.AssetId,
        x.RentalDate
    });
        modelBuilder.Entity<ReservationAssetDay>()
    .HasOne(x => x.ReservationItem)
    .WithMany(x => x.ReservedDays)
    .HasForeignKey(x => new
    {
        x.OrganizationId,
        x.ReservationId,
        x.AssetId
    })
    .HasPrincipalKey(x => new
    {
        x.OrganizationId,
        x.ReservationId,
        x.AssetId
    })
    .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Reservation>()
    .HasQueryFilter(x =>
        x.OrganizationId == CurrentOrganizationId);

        modelBuilder.Entity<ReservationItem>()
            .HasQueryFilter(x =>
                x.OrganizationId == CurrentOrganizationId);

        modelBuilder.Entity<ReservationAssetDay>()
            .HasQueryFilter(x =>
                x.OrganizationId == CurrentOrganizationId);


        modelBuilder.Entity<Reservation>()
    .ToTable(t =>
    {
        t.HasCheckConstraint(
            "CK_Reservations_DateRange",
            "[EndDate] > [StartDate] AND " +
            "DATEDIFF(day, [StartDate], [EndDate]) <= 90");

        t.HasCheckConstraint(
            "CK_Reservations_TotalRentalAmount",
            "[TotalRentalAmount] >= 0");

        t.HasCheckConstraint(
            "CK_Reservations_TotalSecurityDeposit",
            "[TotalSecurityDeposit] >= 0");
    });

        modelBuilder.Entity<ReservationItem>()
            .ToTable(t =>
            {
                t.HasCheckConstraint(
                    "CK_ReservationItems_DailyRate",
                    "[DailyRate] > 0");

                t.HasCheckConstraint(
                    "CK_ReservationItems_SecurityDeposit",
                    "[SecurityDeposit] >= 0");

                t.HasCheckConstraint(
    "CK_ReservationItems_HandoverState",
    """
    (
        [CheckedOutAtUtc] IS NULL
        AND [CheckoutCondition] IS NULL
        AND [ReturnedAtUtc] IS NULL
    )
    OR
    (
        [CheckedOutAtUtc] IS NOT NULL
        AND [CheckoutCondition] IS NOT NULL
        AND [CheckoutCondition] IN (1, 2, 3, 4)
        AND
        (
            [ReturnedAtUtc] IS NULL
            OR [ReturnedAtUtc] >= [CheckedOutAtUtc]
        )
    )
    """);
            });
        modelBuilder.Entity<ReservationItem>()
    .HasIndex(x => new
    {
        x.OrganizationId,
        x.AssetId
    })
    .IsUnique()
    .HasFilter(
        "[CheckedOutAtUtc] IS NOT NULL AND " +
        "[ReturnedAtUtc] IS NULL")
    .HasDatabaseName(
        "UX_ReservationItems_ActiveCheckout");

        modelBuilder.Entity<Reservation>()
    .HasOne<ApplicationUser>()
    .WithMany()
    .HasForeignKey(x => new
    {
        x.OrganizationId,
        x.CheckedOutByUserId
    })
    .HasPrincipalKey(x => new
    {
        x.OrganizationId,
        x.Id
    })
    .OnDelete(DeleteBehavior.Restrict);
    }

}