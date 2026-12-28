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
.AddEntityFrameworkStores<RentHubDbContext>();
QuestPDF.Settings.License =
    QuestPDF.Infrastructure.LicenseType.Community;
// Dependency Injection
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
            // Preserve existing custom validation

            await existingValidation(context);

            if (context.Result is { Succeeded: false })
                return;

            var principal = context.Principal;

            // Validate user and organization claims

            if (!Guid.TryParse(
                    principal?.FindFirst("sub")?.Value,
                    out var userId) ||
                !Guid.TryParse(
                    principal?.FindFirst("organizationId")?.Value,
                    out var organizationId) ||
                userId == Guid.Empty ||
                organizationId == Guid.Empty)
            {
                context.Fail("Invalid token.");
                return;
            }

            var dbContext = context.HttpContext.RequestServices
                .GetRequiredService<RentHubDbContext>();

            var cancellationToken =
                context.HttpContext.RequestAborted;

            // Verify user and organization are active

            var isActive = await dbContext.Users.AnyAsync(
                x => x.Id == userId &&
                     x.OrganizationId == organizationId &&
                     x.IsActive &&
                     dbContext.Organizations.Any(o =>
                         o.Id == organizationId && o.IsActive),
                cancellationToken);

            if (!isActive)
            {
                context.Fail("Account is unavailable.");
                return;
            }

            // Retrieve current database roles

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

            // Compare current roles and token roles

            var roleSet = new HashSet<string>(
                currentRoles,
                StringComparer.Ordinal);

            if (!roleSet.SetEquals(tokenRoles))
            {
                context.Fail(
                    "Permissions changed. Please log in again.");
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

if (app.Environment.IsDevelopment())
{
    app.UseCors("AngularDev");
}

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();