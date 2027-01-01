using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using RentHub.Domain.Entities;
using RentHub.Infrastructure.Identity;
using RentHub.Application.Interfaces;

namespace RentHub.Infrastructure.Data;

public partial class RentHubDbContext : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>
{
    private readonly ICurrentTenant _currentTenant;

    private Guid? CurrentOrganizationId =>
        _currentTenant.OrganizationId;

    private Guid? CurrentUserId =>
    _currentTenant.UserId;

    // Constructor
    public RentHubDbContext(
        DbContextOptions<RentHubDbContext> options,
        ICurrentTenant currentTenant)
        : base(options)
    {
        _currentTenant = currentTenant;
    }

    // Database tables

    public DbSet<Organization> Organizations
        => Set<Organization>();

    public DbSet<Branch> Branches
        => Set<Branch>();

    public DbSet<Category> Categories
        => Set<Category>();

    public DbSet<Asset> Assets
        => Set<Asset>();

    public DbSet<AssetImage> AssetImages
        => Set<AssetImage>();

    public DbSet<Customer> Customers
        => Set<Customer>();

    public DbSet<Reservation> Reservations
        => Set<Reservation>();

    public DbSet<ReservationItem> ReservationItems
        => Set<ReservationItem>();

    public DbSet<ReservationAssetDay> ReservationAssetDays
        => Set<ReservationAssetDay>();

    public DbSet<Invoice> Invoices => Set<Invoice>();

    public DbSet<PaymentTransaction> PaymentTransactions
    => Set<PaymentTransaction>();

    public DbSet<AssetMaintenance> MaintenanceRecords
    => Set<AssetMaintenance>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public DbSet<Notification> Notifications =>
    Set<Notification>();


    protected override void OnModelCreating(
        ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // ============================================
        // BRANCH CONFIGURATION
        // ============================================

        modelBuilder.Entity<Branch>()
            .HasOne(x => x.Organization)
            .WithMany()
            .HasForeignKey(x => x.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Branch>()
            .HasQueryFilter(x =>
                x.OrganizationId == CurrentOrganizationId);

        // ============================================
        // CATEGORY CONFIGURATION
        // ============================================

        modelBuilder.Entity<Category>()
            .HasIndex(x => new
            {
                x.OrganizationId,
                x.Name
            })
            .IsUnique();

        modelBuilder.Entity<Category>()
            .HasOne(x => x.Organization)
            .WithMany()
            .HasForeignKey(x => x.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Category>()
            .HasQueryFilter(x =>
                x.OrganizationId == CurrentOrganizationId);

        // ============================================
        // ASSET CONFIGURATION
        // ============================================

        modelBuilder.Entity<Asset>()
            .HasIndex(x => new
            {
                x.OrganizationId,
                x.AssetCode
            })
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

        // Asset and Organization relationship

        modelBuilder.Entity<Asset>()
            .HasOne(x => x.Organization)
            .WithMany()
            .HasForeignKey(x => x.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);

        // Tenant isolation

        modelBuilder.Entity<Asset>()
            .HasQueryFilter(x =>
                x.OrganizationId == CurrentOrganizationId);

        // ============================================
        // APPLICATION USER CONFIGURATION
        // ============================================

        modelBuilder.Entity<ApplicationUser>()
            .HasOne(x => x.Organization)
            .WithMany()
            .HasForeignKey(x => x.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);

        // Unique user email

        modelBuilder.Entity<ApplicationUser>()
            .HasIndex(x => x.NormalizedEmail)
            .IsUnique();

        // ============================================
        // ASSET IMAGE CONFIGURATION
        // ============================================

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

        // Unique storage key

        modelBuilder.Entity<AssetImage>()
            .HasIndex(x => x.StorageKey)
            .IsUnique();

        // Only one primary image per asset

        modelBuilder.Entity<AssetImage>()
            .HasIndex(x => new
            {
                x.OrganizationId,
                x.AssetId,
                x.IsPrimary
            })
            .IsUnique()
            .HasFilter("[IsPrimary] = 1");

        // Tenant isolation

        modelBuilder.Entity<AssetImage>()
            .HasQueryFilter(x =>
                x.OrganizationId == CurrentOrganizationId);

        // ============================================
        // CUSTOMER CONFIGURATION
        // ============================================

        // Unique customer code

        modelBuilder.Entity<Customer>()
            .HasIndex(x => new
            {
                x.OrganizationId,
                x.CustomerCode
            })
            .IsUnique();

        // Customer search index

        modelBuilder.Entity<Customer>()
            .HasIndex(x => new
            {
                x.OrganizationId,
                x.Phone
            });

        // Customer and Organization relationship

        modelBuilder.Entity<Customer>()
            .HasOne(x => x.Organization)
            .WithMany()
            .HasForeignKey(x => x.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);

        // Tenant isolation

        modelBuilder.Entity<Customer>()
            .HasQueryFilter(x =>
                x.OrganizationId == CurrentOrganizationId);

        // ============================================
        // RESERVATION CONFIGURATION
        // ============================================

        // Unique reservation code

        modelBuilder.Entity<Reservation>()
            .HasIndex(x => new
            {
                x.OrganizationId,
                x.ReservationCode
            })
            .IsUnique();

        // Reservation and Organization relationship

        modelBuilder.Entity<Reservation>()
            .HasOne(x => x.Organization)
            .WithMany()
            .HasForeignKey(x => x.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);

        // Reservation and Customer relationship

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

        // Checkout employee relationship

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

        // Return employee relationship

        modelBuilder.Entity<Reservation>()
            .HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => new
            {
                x.OrganizationId,
                x.ReturnedByUserId
            })
            .HasPrincipalKey(x => new
            {
                x.OrganizationId,
                x.Id
            })
            .OnDelete(DeleteBehavior.Restrict);

        // Tenant isolation

        modelBuilder.Entity<Reservation>()
            .HasQueryFilter(x =>
                x.OrganizationId == CurrentOrganizationId);

        // Reservation check constraints

        modelBuilder.Entity<Reservation>()
            .ToTable(t =>
            {
                // Valid rental date range

                t.HasCheckConstraint(
                    "CK_Reservations_DateRange",
                    "[EndDate] > [StartDate] AND " +
                    "DATEDIFF(day, [StartDate], [EndDate]) <= 90");

                // Non-negative rental amount

                t.HasCheckConstraint(
                    "CK_Reservations_TotalRentalAmount",
                    "[TotalRentalAmount] >= 0");

                // Non-negative security deposit

                t.HasCheckConstraint(
                    "CK_Reservations_TotalSecurityDeposit",
                    "[TotalSecurityDeposit] >= 0");

                // Valid reservation return state

                t.HasCheckConstraint(
                    "CK_Reservations_ReturnState",
                    """
                    (
                        [ReturnedAtUtc] IS NULL
                        AND [ReturnedByUserId] IS NULL
                        AND [LateDays] IS NULL
                        AND [Status] <> 4
                    )
                    OR
                    (
                        [ReturnedAtUtc] IS NOT NULL
                        AND [ReturnedByUserId] IS NOT NULL
                        AND [CheckedOutAtUtc] IS NOT NULL
                        AND [ReturnedAtUtc] >= [CheckedOutAtUtc]
                        AND [LateDays] IS NOT NULL
                        AND [LateDays] >= 0
                        AND [Status] = 4
                    )
                    """);
            });

        // ============================================
        // RESERVATION ITEM CONFIGURATION
        // ============================================

        // ReservationItem and Reservation relationship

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

        // ReservationItem and Asset relationship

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

        // Prevent simultaneous physical checkouts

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

        // Tenant isolation

        modelBuilder.Entity<ReservationItem>()
            .HasQueryFilter(x =>
                x.OrganizationId == CurrentOrganizationId);

        // Reservation item check constraints

        modelBuilder.Entity<ReservationItem>()
            .ToTable(t =>
            {
                // Positive daily rental rate

                t.HasCheckConstraint(
                    "CK_ReservationItems_DailyRate",
                    "[DailyRate] > 0");

                // Non-negative security deposit

                t.HasCheckConstraint(
                    "CK_ReservationItems_SecurityDeposit",
                    "[SecurityDeposit] >= 0");

                // Valid checkout and return timestamps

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

                // Valid return inspection

                t.HasCheckConstraint(
                    "CK_ReservationItems_ReturnInspection",
                    """
                    (
                        [ReturnedAtUtc] IS NULL
                        AND [ReturnCondition] IS NULL
                        AND [DamageReported] IS NULL
                        AND [DamageDescription] IS NULL
                    )
                    OR
                    (
                        [ReturnedAtUtc] IS NOT NULL
                        AND [ReturnCondition] IS NOT NULL
                        AND [ReturnCondition] IN (1, 2, 3, 4)
                        AND [DamageReported] IS NOT NULL
                        AND
                        (
                            (
                                [DamageReported] = 0
                                AND [DamageDescription] IS NULL
                            )
                            OR
                            (
                                [DamageReported] = 1
                                AND [DamageDescription] IS NOT NULL
                                AND LEN(LTRIM(RTRIM([DamageDescription]))) > 0
                            )
                        )
                    )
                    """);
            });

        // ============================================
        // RESERVATION ASSET DAY CONFIGURATION
        // ============================================

        // Composite primary key
        // Prevents double booking

        modelBuilder.Entity<ReservationAssetDay>()
            .HasKey(x => new
            {
                x.OrganizationId,
                x.AssetId,
                x.RentalDate
            });

        // ReservationAssetDay and ReservationItem relationship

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

        // Tenant isolation

        modelBuilder.Entity<ReservationAssetDay>()
            .HasQueryFilter(x =>
                x.OrganizationId == CurrentOrganizationId);

        // Invoice configuration

        modelBuilder.Entity<Invoice>(entity =>
        {
            // Unique invoice number per organization

            entity.HasIndex(x => new
            {
                x.OrganizationId,
                x.InvoiceNumber
            })
            .IsUnique();

            // Only one invoice per reservation

            entity.HasIndex(x => new
            {
                x.OrganizationId,
                x.ReservationId
            })
            .IsUnique();

            // Monetary precision

            entity.Property(x => x.RentalAmount)
                .HasPrecision(18, 2);

            entity.Property(x => x.LateFee)
                .HasPrecision(18, 2);

            entity.Property(x => x.DamageFee)
                .HasPrecision(18, 2);

            entity.Property(x => x.TotalAmount)
                .HasPrecision(18, 2);

            // Organization relationship

            entity.HasOne(x => x.Organization)
                .WithMany()
                .HasForeignKey(x => x.OrganizationId)
                .OnDelete(DeleteBehavior.Restrict);

            // Reservation relationship

            entity.HasOne(x => x.Reservation)
                .WithMany()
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

            // User who issued the invoice

            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(x => new
                {
                    x.OrganizationId,
                    x.IssuedByUserId
                })
                .HasPrincipalKey(x => new
                {
                    x.OrganizationId,
                    x.Id
                })
                .OnDelete(DeleteBehavior.Restrict);

            // Database constraints

            entity.ToTable(table =>
            {
                table.HasCheckConstraint(
                    "CK_Invoice_NonNegativeAmounts",
                    """
            [RentalAmount] >= 0 AND
            [LateFee] >= 0 AND
            [DamageFee] >= 0 AND
            [TotalAmount] >= 0
            """);

                table.HasCheckConstraint(
                    "CK_Invoice_TotalAmount",
                    """
            [TotalAmount] =
                [RentalAmount] + [LateFee] + [DamageFee]
            """);

                table.HasCheckConstraint(
                    "CK_Invoice_DamageFeeReason",
                    """
            [DamageFee] = 0 OR
            (
                [DamageFeeReason] IS NOT NULL AND
                LEN(LTRIM(RTRIM([DamageFeeReason]))) > 0
            )
            """);
            });

            // Tenant isolation

            entity.HasQueryFilter(x =>
                x.OrganizationId == CurrentOrganizationId);
        });

        // Payment transaction configuration

        modelBuilder.Entity<PaymentTransaction>(entity =>
        {
            entity.Property(x => x.Amount)
                .HasPrecision(18, 2);

            // Prevent duplicate payment requests

            entity.HasIndex(x => new
            {
                x.OrganizationId,
                x.RequestId
            })
            .IsUnique();

            // Optimize payment balance queries

            entity.HasIndex(x => new
            {
                x.OrganizationId,
                x.ReservationId,
                x.Kind
            });

            // Organization relationship

            entity.HasOne(x => x.Organization)
                .WithMany()
                .HasForeignKey(x => x.OrganizationId)
                .OnDelete(DeleteBehavior.Restrict);

            // Reservation relationship

            entity.HasOne(x => x.Reservation)
                .WithMany()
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

            // Employee relationship

            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(x => new
                {
                    x.OrganizationId,
                    x.RecordedByUserId
                })
                .HasPrincipalKey(x => new
                {
                    x.OrganizationId,
                    x.Id
                })
                .OnDelete(DeleteBehavior.Restrict);

            // Database constraints

            entity.ToTable(table =>
            {
                table.HasCheckConstraint(
                    "CK_PaymentTransaction_Amount",
                    "[Amount] > 0");

                table.HasCheckConstraint(
                    "CK_PaymentTransaction_Kind",
                    "[Kind] IN (1, 2, 3, 4)");

                table.HasCheckConstraint(
                    "CK_PaymentTransaction_Method",
                    """
            (
                [Kind] IN (1, 2, 3) AND
                [Method] IS NOT NULL AND
                [Method] IN (1, 2, 3, 4)
            )
            OR
            (
                [Kind] = 4 AND
                [Method] IS NULL
            )
            """);

                table.HasCheckConstraint(
                    "CK_PaymentTransaction_Reference",
                    """
            [Method] IS NULL OR
            [Method] = 1 OR
            (
                [ReferenceNumber] IS NOT NULL AND
                LEN(LTRIM(RTRIM([ReferenceNumber]))) > 0
            )
            """);
            });

            // Tenant isolation

            entity.HasQueryFilter(x =>
                x.OrganizationId == CurrentOrganizationId);
        });
        // Asset maintenance configuration

        modelBuilder.Entity<AssetMaintenance>(entity =>
        {
            // Unique maintenance code

            entity.HasIndex(x => new
            {
                x.OrganizationId,
                x.MaintenanceCode
            })
            .IsUnique();

            // Only one active maintenance job per asset

            entity.HasIndex(x => new
            {
                x.OrganizationId,
                x.AssetId
            })
            .IsUnique()
            .HasFilter("[ClosedAtUtc] IS NULL")
            .HasDatabaseName("UX_AssetMaintenance_OpenJob");

            // Optimize asset maintenance history

            entity.HasIndex(x => new
            {
                x.OrganizationId,
                x.AssetId,
                x.CreatedAtUtc
            });

            // Optimize maintenance status filtering

            entity.HasIndex(x => new
            {
                x.OrganizationId,
                x.Status,
                x.CreatedAtUtc
            });

            // Monetary precision

            entity.Property(x => x.ActualCost)
                .HasPrecision(18, 2);

            // Concurrency configuration

            entity.Property(x => x.RowVersion)
                .IsRowVersion();

            // Organization relationship

            entity.HasOne(x => x.Organization)
                .WithMany()
                .HasForeignKey(x => x.OrganizationId)
                .OnDelete(DeleteBehavior.Restrict);

            // Asset relationship

            entity.HasOne(x => x.Asset)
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

            // Employee who opened maintenance

            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(x => new
                {
                    x.OrganizationId,
                    x.OpenedByUserId
                })
                .HasPrincipalKey(x => new
                {
                    x.OrganizationId,
                    x.Id
                })
                .OnDelete(DeleteBehavior.Restrict);

            // Employee who started maintenance

            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(x => new
                {
                    x.OrganizationId,
                    x.StartedByUserId
                })
                .HasPrincipalKey(x => new
                {
                    x.OrganizationId,
                    x.Id
                })
                .OnDelete(DeleteBehavior.Restrict);

            // Employee who closed maintenance

            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(x => new
                {
                    x.OrganizationId,
                    x.ClosedByUserId
                })
                .HasPrincipalKey(x => new
                {
                    x.OrganizationId,
                    x.Id
                })
                .OnDelete(DeleteBehavior.Restrict);

            // Database constraints

            entity.ToTable("MaintenanceRecords", table =>
            {
                // Valid maintenance type

                table.HasCheckConstraint(
                    "CK_Maintenance_Type",
                    "[Type] IN (1, 2, 3)");

                // Valid maintenance status

                table.HasCheckConstraint(
                    "CK_Maintenance_Status",
                    "[Status] IN (1, 2, 3, 4)");

                // Previous status excludes retired assets

                table.HasCheckConstraint(
                    "CK_Maintenance_PreviousAssetStatus",
                    "[PreviousAssetStatus] IN (1, 2, 4)");

                // Start information must be consistent

                table.HasCheckConstraint(
                    "CK_Maintenance_StartInformation",
                    """
            (
                [StartedAtUtc] IS NULL AND
                [StartedByUserId] IS NULL
            )
            OR
            (
                [StartedAtUtc] IS NOT NULL AND
                [StartedByUserId] IS NOT NULL AND
                [StartedAtUtc] >= [CreatedAtUtc]
            )
            """);

                // Maintenance lifecycle

                table.HasCheckConstraint(
                    "CK_Maintenance_Lifecycle",
                    """
            (
                [Status] = 1 AND
                [StartedAtUtc] IS NULL AND
                [ClosedAtUtc] IS NULL
            )
            OR
            (
                [Status] = 2 AND
                [StartedAtUtc] IS NOT NULL AND
                [ClosedAtUtc] IS NULL
            )
            OR
            (
                [Status] = 3 AND
                [StartedAtUtc] IS NOT NULL AND
                [ClosedAtUtc] IS NOT NULL
            )
            OR
            (
                [Status] = 4 AND
                [StartedAtUtc] IS NULL AND
                [ClosedAtUtc] IS NOT NULL
            )
            """);

                // Closure information

                table.HasCheckConstraint(
                    "CK_Maintenance_ClosureInformation",
                    """
            (
                [ClosedAtUtc] IS NULL AND
                [ClosedByUserId] IS NULL AND
                [ResolutionNotes] IS NULL
            )
            OR
            (
                [ClosedAtUtc] IS NOT NULL AND
                [ClosedByUserId] IS NOT NULL AND
                [ClosedAtUtc] >= [CreatedAtUtc] AND
                (
                    [StartedAtUtc] IS NULL OR
                    [ClosedAtUtc] >= [StartedAtUtc]
                ) AND
                [ResolutionNotes] IS NOT NULL AND
                LEN(LTRIM(RTRIM([ResolutionNotes]))) > 0
            )
            """);

                // Maintenance result validation
                table.HasCheckConstraint(
                     "CK_Maintenance_Result",
                 """
                     (
                    [Status] = 3 AND
                   [ActualCost] IS NOT NULL AND
                    [ActualCost] >= 0 AND
                     [ResultCondition] IS NOT NULL AND
                   [ResultCondition] IN (1, 2, 3, 4) AND
                     [PassedInspection] IS NOT NULL AND
                      (
                         [PassedInspection] = 0 OR
                    [ResultCondition] IN (1, 2, 3)
                       )
                     )
                             OR
                        (
                       [Status] <> 3 AND
                       [ActualCost] IS NULL AND
                          [ResultCondition] IS NULL AND
                          [PassedInspection] IS NULL
              )
              """);
            });

            // Tenant isolation

            entity.HasQueryFilter(x =>
                x.OrganizationId == CurrentOrganizationId);
        });


        modelBuilder.Entity<ApplicationUser>()
                .Property(x => x.TokenVersion)
                .HasDefaultValueSql("NEWID()");

        // AUDIT LOG CONFIGURATION

        modelBuilder.Entity<AuditLog>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.Property(x => x.EntityType)
                .HasMaxLength(100)
                .IsRequired();

            entity.Property(x => x.ChangedProperties)
                .HasMaxLength(4000);

            entity.Property(x => x.PreviousStatus)
                .HasMaxLength(50);

            entity.Property(x => x.NewStatus)
                .HasMaxLength(50);

            // Index for organization activity history

            entity.HasIndex(x => new
            {
                x.OrganizationId,
                x.OccurredAtUtc
            });

            // Index for individual entity history

            entity.HasIndex(x => new
            {
                x.OrganizationId,
                x.EntityType,
                x.EntityId
            });

            // Index for employee activity

            entity.HasIndex(x => new
            {
                x.OrganizationId,
                x.ActorUserId,
                x.OccurredAtUtc
            });

            // Organization relationship

            entity.HasOne<Organization>()
                .WithMany()
                .HasForeignKey(x => x.OrganizationId)
                .OnDelete(DeleteBehavior.Restrict);

            // Tenant isolation

            entity.HasQueryFilter(x =>
                x.OrganizationId == CurrentOrganizationId);

            entity.HasIndex(x => new
            {
                x.OrganizationId,
                x.RelatedAssetId,
                x.OccurredAtUtc
            });

            entity.HasIndex(x => new
            {
                x.OrganizationId,
                x.RelatedReservationId,
                x.OccurredAtUtc
            });

            entity.HasIndex(x => new
            {
                x.OrganizationId,
                x.RelatedCustomerId,
                x.OccurredAtUtc
            });

            modelBuilder.Entity<Notification>(entity =>
            {
                entity.HasKey(x => x.Id);

                entity.Property(x => x.Title)
                    .HasMaxLength(150)
                    .IsRequired();

                entity.Property(x => x.Message)
                    .HasMaxLength(1000)
                    .IsRequired();

                entity.Property(x => x.EntityType)
                    .HasMaxLength(100);

                entity.Property(x => x.DeduplicationKey)
                    .HasMaxLength(160);

                // Notification listing index

                entity.HasIndex(x => new
                {
                    x.OrganizationId,
                    x.RecipientUserId,
                    x.CreatedAtUtc
                });

                // Unread notification index

                entity.HasIndex(x => new
                {
                    x.OrganizationId,
                    x.RecipientUserId,
                    x.ReadAtUtc
                });

                // Prevent duplicate automated notifications

                entity.HasIndex(x => new
                {
                    x.OrganizationId,
                    x.RecipientUserId,
                    x.DeduplicationKey
                })
                .IsUnique()
                .HasFilter("[DeduplicationKey] IS NOT NULL");

                // Employee relationship

                entity.HasOne<ApplicationUser>()
                    .WithMany()
                    .HasForeignKey(x => new
                    {
                        x.OrganizationId,
                        x.RecipientUserId
                    })
                    .HasPrincipalKey(x => new
                    {
                        x.OrganizationId,
                        x.Id
                    })
                    .OnDelete(DeleteBehavior.Restrict);

                // Tenant and employee isolation

                entity.HasQueryFilter(x =>
                    x.OrganizationId == CurrentOrganizationId &&
                    x.RecipientUserId == CurrentUserId);
            });
        });
    }
}