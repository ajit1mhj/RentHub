using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.EntityFrameworkCore;
using RentHub.Application.Interfaces;
using RentHub.Infrastructure;
using RentHub.Infrastructure.Data;
using RentHub.Infrastructure.Identity;
using RentHub.Infrastructure.Services;
using RentHub.Api.Services;
using System.Threading.RateLimiting;
using RentHub.Api.BackgroundServices;

var builder = WebApplication.CreateBuilder(args);

// Database configuration
var connectionString = builder.Configuration
    .GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "Database connection string was not found.");

builder.Services.AddInfrastructure(connectionString);

// ASP.NET Core Identity
builder.Services.AddIdentityCore<ApplicationUser>(options =>
{
    options.User.RequireUniqueEmail = true;

    options.Password.RequiredLength = 8;
    options.Password.RequireDigit = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireNonAlphanumeric = true;

    options.Lockout.DefaultLockoutTimeSpan =
        TimeSpan.FromMinutes(10);

    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.AllowedForNewUsers = true;
})
.AddRoles<IdentityRole<Guid>>()
.AddSignInManager()
.AddEntityFrameworkStores<RentHubDbContext>()
.AddDefaultTokenProviders();


QuestPDF.Settings.License =
    QuestPDF.Infrastructure.LicenseType.Community;


// Dependency Injection

builder.Services.AddDataProtection();

builder.Services.Configure<DataProtectionTokenProviderOptions>(
    options =>
    {
        options.TokenLifespan = TimeSpan.FromMinutes(30);
    });

builder.Services.AddHttpContextAccessor();

builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<JwtTokenService>();
builder.Services.AddScoped<ICurrentTenant, CurrentTenant>();
builder.Services.AddScoped<IBranchService, BranchService>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddScoped<IAssetService, AssetService>();
builder.Services.AddScoped<IAssetImageStorage, LocalAssetImageStorage>();
builder.Services.AddScoped<IAssetImageService, AssetImageService>();
builder.Services.AddScoped<AssetQrCodeService>();
builder.Services.AddScoped<ICustomerService, CustomerService>();
builder.Services.AddScoped<IAssetAvailabilityService, AssetAvailabilityService>();
builder.Services.AddScoped<IReservationService,ReservationService>();
builder.Services.AddScoped<IInvoiceService, InvoiceService>();
builder.Services.AddScoped<IPaymentService, PaymentService>();
builder.Services.AddScoped<IDepositService, DepositService>();
builder.Services.AddScoped<IInvoicePdfService,InvoicePdfService>();
builder.Services.AddScoped<IReportService, ReportService>();
builder.Services.AddScoped<IMaintenanceService,MaintenanceService>();
builder.Services.AddScoped<IEmployeeService,EmployeeService>();
builder.Services.AddScoped<IAccountEmailSender,MailpitEmailSender>();
builder.Services.AddScoped<IPasswordRecoveryService,PasswordRecoveryService>();
builder.Services.AddScoped<IAuditLogService,AuditLogService>();
builder.Services.AddScoped<INotificationService,NotificationService>();
builder.Services.AddScoped<IOverdueRentalAlertService,OverdueRentalAlertService>();
builder.Services.AddHostedService<OverdueRentalBackgroundService>();
// JWT Configuration

var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException(
        "JWT signing key is missing.");

var signingKey = Convert.FromBase64String(jwtKey);

if (signingKey.Length < 32)
{
    throw new InvalidOperationException(
        "JWT signing key must contain at least 32 bytes.");
}

var jwtIssuer = builder.Configuration["Jwt:Issuer"]
    ?? throw new InvalidOperationException(
        "JWT issuer is missing.");

var jwtAudience = builder.Configuration["Jwt:Audience"]
    ?? throw new InvalidOperationException(
        "JWT audience is missing.");

// Authentication
builder.Services.AddAuthentication(
    JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;

        options.TokenValidationParameters =
            new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,

                ValidIssuer = jwtIssuer,
                ValidAudience = jwtAudience,

                IssuerSigningKey =
                    new SymmetricSecurityKey(signingKey),

                ValidAlgorithms =
                    new[] { SecurityAlgorithms.HmacSha256 },

                NameClaimType = "name",
                RoleClaimType = "role",

                ClockSkew = TimeSpan.FromSeconds(30)
            };

        var existingValidation = options.Events.OnTokenValidated;

        options.Events.OnTokenValidated = async context =>
        {
            await existingValidation(context);

            if (context.Result is { Succeeded: false })
                return;

            var principal = context.Principal;

            // Validate user ID

            if (!Guid.TryParse(
                principal?.FindFirst("sub")?.Value,
                out var userId) ||
                userId == Guid.Empty)
            {
                context.Fail("Invalid token.");
                return;
            }

            // Validate organization ID

            if (!Guid.TryParse(
                principal?.FindFirst("organizationId")?.Value,
                out var organizationId) ||
                organizationId == Guid.Empty)
            {
                context.Fail("Invalid token.");
                return;
            }

            // Validate token version

            if (!Guid.TryParse(
                principal?.FindFirst("token_version")?.Value,
                out var tokenVersion) ||
                tokenVersion == Guid.Empty)
            {
                context.Fail("Invalid token version.");
                return;
            }

            var dbContext = context.HttpContext.RequestServices
                .GetRequiredService<RentHubDbContext>();

            var cancellationToken =
                context.HttpContext.RequestAborted;

            // Validate current account and token version

            var isValid = await dbContext.Users.AnyAsync(
                x => x.Id == userId &&
                     !x.IsInvitationPending &&
                     x.OrganizationId == organizationId &&
                     x.IsActive &&
                     x.TokenVersion == tokenVersion &&
                     dbContext.Organizations.Any(o =>
                         o.Id == organizationId &&
                         o.IsActive),
                cancellationToken);

            if (!isValid)
            {
                context.Fail("Session is no longer valid.");
                return;
            }

            // Retrieve current roles

            var currentRoles = await
                (
                    from userRole in dbContext.UserRoles
                    join role in dbContext.Roles
                        on userRole.RoleId equals role.Id
                    where userRole.UserId == userId &&
                          role.Name != null
                    select role.Name!
                )
                .ToListAsync(cancellationToken);

            // Retrieve JWT roles

            var tokenRoles = principal!
                .FindAll("role")
                .Select(x => x.Value);

            // Compare database and token roles

            var roleSet = new HashSet<string>(
                currentRoles,
                StringComparer.Ordinal);

            if (!roleSet.SetEquals(tokenRoles))
            {
                context.Fail("Permissions have changed.");
            }
        };

        // Validate current user and tenant membership
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var principal = context.Principal;

                var userId =
                    principal?.FindFirst("sub")?.Value;

                var organizationClaim =
                    principal?.FindFirst("organizationId")?.Value;

                // Validate JWT claims
                if (!Guid.TryParse(userId, out var parsedUserId) ||
                    !Guid.TryParse(
                        organizationClaim,
                        out var organizationId) ||
                    parsedUserId == Guid.Empty ||
                    organizationId == Guid.Empty)
                {
                    context.Fail("Invalid tenant claims.");
                    return;
                }

                var services =
                    context.HttpContext.RequestServices;

                var userManager = services
                    .GetRequiredService<UserManager<ApplicationUser>>();

                var dbContext = services
                    .GetRequiredService<RentHubDbContext>();

                // Validate current user
                var user = await userManager.FindByIdAsync(
                    parsedUserId.ToString());

                if (user == null ||
                    !user.IsActive ||
                    user.TwoFactorEnabled ||
                    user.OrganizationId != organizationId)
                {
                    context.Fail("Invalid organization membership.");
                    return;
                }

                // Validate organization status
                var organizationActive =
                    await dbContext.Organizations.AnyAsync(
                        x => x.Id == organizationId &&
                             x.IsActive,
                        context.HttpContext.RequestAborted);

                if (!organizationActive)
                {
                    context.Fail("Organization is inactive.");
                    return;
                }

                // Validate current user roles
                var currentRoles =
                    await userManager.GetRolesAsync(user);

                var tokenRoles = principal!.FindAll("role")
                    .Select(x => x.Value);

                if (!new HashSet<string>(currentRoles)
                    .SetEquals(tokenRoles))
                {
                    context.Fail("User permissions have changed.");
                    return;
                }
            }
        };
    });

//rate limiting for account recovery requests
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode =
        StatusCodes.Status429TooManyRequests;

    options.AddPolicy("AccountRecovery", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey:
                context.Connection.RemoteIpAddress?.ToString()
                ?? "unknown",
            factory: _ =>
                new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 5,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                    AutoReplenishment = true
                }));
});
builder.Services.AddAuthorization();

// CORS for Angular development
builder.Services.AddCors(options =>
{
    options.AddPolicy("AngularDev", policy =>
    {
        policy.WithOrigins(
                "http://localhost:4200",
                "http://127.0.0.1:4200")
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

// Controllers and OpenAPI
builder.Services.AddControllers();
builder.Services.AddOpenApi();

var app = builder.Build();

// Development configuration
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    using var scope = app.Services.CreateScope();

    var roleManager = scope.ServiceProvider
        .GetRequiredService<RoleManager<IdentityRole<Guid>>>();

    await RoleSeeder.SeedAsync(roleManager);
}

// Middleware pipeline
app.UseHttpsRedirection();

app.UseRouting();

if (app.Environment.IsDevelopment())
{
    app.UseCors("AngularDev");
}

app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();