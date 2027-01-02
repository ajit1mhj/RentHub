using System;
using System.Collections.Generic;
using System.Text;
using System.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using RentHub.Application.Common;
using RentHub.Application.DTOs.Employees;
using RentHub.Application.Interfaces;
using RentHub.Infrastructure.Data;
using RentHub.Infrastructure.Identity;
using Microsoft.Extensions.Logging;
using RentHub.Domain.Enums;


namespace RentHub.Infrastructure.Services;

public class EmployeeService : IEmployeeService
{
    private readonly RentHubDbContext _context;
    private readonly ICurrentTenant _currentTenant;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole<Guid>> _roleManager;
    private readonly IAccountEmailSender _emailSender;
    private readonly ILogger<EmployeeService> _logger;
    private static readonly string[] AllowedEmployeeRoles =
    {
        AppRoles.Manager,
        AppRoles.Staff,
        AppRoles.Accountant
    };

    public EmployeeService(
        RentHubDbContext context,
        ICurrentTenant currentTenant,
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole<Guid>> roleManager)
    {
        _context = context;
        _currentTenant = currentTenant;
        _userManager = userManager;
        _roleManager = roleManager;
    }

    public EmployeeService(
    RentHubDbContext context,
    ICurrentTenant currentTenant,
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole<Guid>> roleManager,
    IAccountEmailSender emailSender,
    ILogger<EmployeeService> logger)
    {
        _context = context;
        _currentTenant = currentTenant;
        _userManager = userManager;
        _roleManager = roleManager;
        _emailSender = emailSender;
        _logger = logger;
    }

    // ==========================================
    // CREATE EMPLOYEE
    // ==========================================

    public async Task<EmployeeResult> CreateAsync(
        CreateEmployeeDto request,
        CancellationToken cancellationToken = default)
    {
        var organizationId = _currentTenant.OrganizationId;
        var userId = _currentTenant.UserId;

        // Validate tenant and employee context

        if (organizationId == null || userId == null)
        {
            return new EmployeeResult(
                EmployeeOperationStatus.Unauthorized);
        }

        // Validate full name

        if (string.IsNullOrWhiteSpace(request.FullName) ||
            request.FullName.Length > 150)
        {
            return InvalidRequest(
                "A valid full name is required.");
        }

        // Validate email

        if (string.IsNullOrWhiteSpace(request.Email) ||
            request.Email.Length > 256)
        {
            return InvalidRequest(
                "A valid email is required.");
        }

        // Validate password length

        if (string.IsNullOrEmpty(request.Password) ||
            request.Password.Length > 128)
        {
            return InvalidRequest(
                "Invalid password.");
        }

        // Validate requested role

        var role = AllowedEmployeeRoles
            .FirstOrDefault(x =>
                string.Equals(
                    x,
                    request.Role?.Trim(),
                    StringComparison.OrdinalIgnoreCase));

        if (role == null)
        {
            return InvalidRequest(
                "Employee role must be Manager, Staff or Accountant.");
        }

        var email = request.Email.Trim();

        try
        {
            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable,
                    cancellationToken);

            // Verify current user is still an active owner

            var authorizationError =
                await ValidateOwnerAsync(
                    organizationId.Value,
                    userId.Value,
                    cancellationToken);

            if (authorizationError.HasValue)
            {
                return new EmployeeResult(
                    authorizationError.Value);
            }

            // Prevent duplicate accounts

            var existingUser =
                await _userManager.FindByEmailAsync(email);

            if (existingUser != null)
            {
                return DuplicateAccount();
            }

            // Verify role exists

            if (!await _roleManager.RoleExistsAsync(role))
            {
                return new EmployeeResult(
                    EmployeeOperationStatus.RoleUnavailable,
                    Message:
                        "Employee role configuration is unavailable.");
            }

            // Create employee account

            var employee = new ApplicationUser
            {
                Id = Guid.NewGuid(),

                OrganizationId = organizationId.Value,

                FullName = request.FullName.Trim(),

                Email = email,

                UserName = email,

                IsActive = true,

                EmailConfirmed = false
            };

            // ASP.NET Core Identity validates and hashes
            // the supplied password

            var createResult =
                await _userManager.CreateAsync(
                    employee,
                    request.Password);

            if (!createResult.Succeeded)
            {
                if (createResult.Errors.Any(x =>
                    x.Code == "DuplicateEmail" ||
                    x.Code == "DuplicateUserName"))
                {
                    return DuplicateAccount();
                }

                return new EmployeeResult(
                    EmployeeOperationStatus.InvalidRequest,

                    Message:
                        "Employee account could not be created.",

                    Errors: createResult.Errors
                        .Select(x => x.Description)
                        .ToArray());
            }

            // Assign employee role

            var roleResult =
                await _userManager.AddToRoleAsync(
                    employee,
                    role);

            if (!roleResult.Succeeded)
            {
                return new EmployeeResult(
                    EmployeeOperationStatus.RoleUnavailable,
                    Message:
                        "Employee role could not be assigned.");
            }

            // Commit account and role together

            var result = MapToDto(
                employee,
                new[] { role });

            await transaction.CommitAsync(
                cancellationToken);
            _context.AddEmployeeSecurityAudit(
                        organizationId.Value,
                        userId.Value,
                        employee.Id,
                        AuditAction.EmployeeCreated,
                        newStatus: "Active");

            await _context.SaveChangesAsync(
                cancellationToken);
            return new EmployeeResult(
                EmployeeOperationStatus.Success,
                result);

        }
        catch (DbUpdateConcurrencyException)
        {
            return EmployeeConflict();
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException
            { Number: 2601 or 2627 })
        {
            return DuplicateAccount();
        }
        catch (SqlException ex)
            when (ex.Number is 2601 or 2627)
        {
            return DuplicateAccount();
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException
            { Number: 1205 })
        {
            return EmployeeConflict();
        }
        catch (SqlException ex)
            when (ex.Number == 1205)
        {
            return EmployeeConflict();
        }
    }

    // ==========================================
    // GET EMPLOYEE BY ID
    // ==========================================

    public async Task<EmployeeResult> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var organizationId = _currentTenant.OrganizationId;
        var userId = _currentTenant.UserId;

        if (organizationId == null || userId == null)
        {
            return new EmployeeResult(
                EmployeeOperationStatus.Unauthorized);
        }

        var authorizationError =
            await ValidateOwnerAsync(
                organizationId.Value,
                userId.Value,
                cancellationToken);

        if (authorizationError.HasValue)
        {
            return new EmployeeResult(
                authorizationError.Value);
        }

        // Retrieve employee from current organization

        var employee = await _context.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.Id == id &&
                     x.OrganizationId == organizationId.Value,
                cancellationToken);

        if (employee == null)
        {
            return new EmployeeResult(
                EmployeeOperationStatus.NotFound);
        }

        // Retrieve employee roles

        var roles =
            await _userManager.GetRolesAsync(employee);

        return new EmployeeResult(
            EmployeeOperationStatus.Success,
            MapToDto(employee, roles.ToArray()));
    }


    // VALIDATE CURRENT OWNER
   

    private async Task<EmployeeOperationStatus?> ValidateOwnerAsync(
        Guid organizationId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        // Verify active organization

        var organizationActive =
            await _context.Organizations.AnyAsync(
                x => x.Id == organizationId &&
                     x.IsActive,
                cancellationToken);

        if (!organizationActive)
        {
            return EmployeeOperationStatus.Forbidden;
        }

        // Verify current user belongs to organization

        var owner = await _context.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.Id == userId &&
                     x.OrganizationId == organizationId &&
                     x.IsActive,
                cancellationToken);

        if (owner == null)
        {
            return EmployeeOperationStatus.Unauthorized;
        }

        // Verify actual role membership in database

        if (!await _userManager.IsInRoleAsync(
            owner,
            AppRoles.Owner))
        {
            return EmployeeOperationStatus.Forbidden;
        }

        return null;
    }


    // MAP EMPLOYEE TO DTO


    private static EmployeeDto MapToDto(
        ApplicationUser employee,
        IReadOnlyList<string> roles)
    {
        return new EmployeeDto(
            employee.Id,
            employee.OrganizationId,
            employee.FullName,
            employee.Email ?? string.Empty,
            employee.IsActive,
            roles,
            employee.CreatedAtUtc,
            employee.IsInvitationPending
        );
    }


    // INVALID REQUEST


    private static EmployeeResult InvalidRequest(
        string message)
    {
        return new EmployeeResult(
            EmployeeOperationStatus.InvalidRequest,
            Message: message);
    }

    // DUPLICATE ACCOUNT
  

    private static EmployeeResult DuplicateAccount()
    {
        return new EmployeeResult(
            EmployeeOperationStatus.DuplicateAccount,
            Message:
                "Account could not be created with the supplied email.");
    }

    
    // CONFLICT
   

    private static EmployeeResult EmployeeConflict()
    {
        return new EmployeeResult(
            EmployeeOperationStatus.Conflict,
            Message:
                "Employee operation conflict. Refresh and try again.");
    }
    // GET ALL EMPLOYEES

    public async Task<EmployeeListResult> GetAllAsync(
        EmployeeQueryDto query,
        CancellationToken cancellationToken = default)
    {
        var organizationId = _currentTenant.OrganizationId;
        var userId = _currentTenant.UserId;

        if (organizationId == null || userId == null)
        {
            return new EmployeeListResult(
                EmployeeOperationStatus.Unauthorized);
        }

        // Verify current owner permissions

        var accessError = await ValidateOwnerAsync(
            organizationId.Value,
            userId.Value,
            cancellationToken);

        if (accessError != null)
        {
            return new EmployeeListResult(
                accessError.Value);
        }

        // Retrieve employees from current organization

        var employees = _context.Users
            .AsNoTracking()
            .Where(x =>
                x.OrganizationId == organizationId.Value);

        // Search by name or email

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();

            employees = employees.Where(x =>
                x.FullName.Contains(search) ||
                (x.Email != null &&
                 x.Email.Contains(search)));
        }

        // Filter by active status

        if (query.IsActive.HasValue)
        {
            employees = employees.Where(x =>
                x.IsActive == query.IsActive.Value);
        }

        // Filter by role

        if (!string.IsNullOrWhiteSpace(query.Role))
        {
            var allowedRoles = new[]
            {
            AppRoles.Owner,
            AppRoles.Manager,
            AppRoles.Staff,
            AppRoles.Accountant
        };

            var selectedRole = allowedRoles.FirstOrDefault(
                x => string.Equals(
                    x,
                    query.Role.Trim(),
                    StringComparison.OrdinalIgnoreCase));

            if (selectedRole == null)
            {
                return new EmployeeListResult(
                    EmployeeOperationStatus.InvalidRequest,
                    Message: "Invalid employee role.");
            }

            var roleUserIds =
                from userRole in _context.UserRoles
                join role in _context.Roles
                    on userRole.RoleId equals role.Id
                where role.Name == selectedRole
                select userRole.UserId;

            employees = employees.Where(x =>
                roleUserIds.Contains(x.Id));
        }

        // Pagination

        var page = Math.Max(query.Page, 1);

        var pageSize = Math.Clamp(
            query.PageSize, 1, 100);

        var totalCount = await employees.CountAsync(
            cancellationToken);

        var offset = (long)(page - 1) * pageSize;

        // Return empty result when page does not exist

        if (offset >= totalCount)
        {
            return new EmployeeListResult(
                EmployeeOperationStatus.Success,
                new PagedResult<EmployeeDto>(
                    Array.Empty<EmployeeDto>(),
                    page,
                    pageSize,
                    totalCount));
        }

        // Retrieve paginated employee information

        var users = await employees
            .OrderByDescending(x => x.CreatedAtUtc)
            .ThenBy(x => x.Id)
            .Skip((int)offset)
            .Take(pageSize)
            .Select(x => new
            {
                x.Id,
                x.OrganizationId,
                x.FullName,
                x.Email,
                x.IsActive,
                x.CreatedAtUtc,
                x.IsInvitationPending
            })
            .ToListAsync(cancellationToken);

        var employeeIds = users
            .Select(x => x.Id)
            .ToArray();

        // Retrieve roles for all paginated employees

        var employeeRoles = await
            (
                from userRole in _context.UserRoles
                join role in _context.Roles
                    on userRole.RoleId equals role.Id
                where employeeIds.Contains(userRole.UserId)
                    && role.Name != null
                select new
                {
                    userRole.UserId,
                    Role = role.Name!
                }
            )
            .ToListAsync(cancellationToken);

        var rolesLookup = employeeRoles.ToLookup(
            x => x.UserId,
            x => x.Role);

        // Map to DTO

        var items = users.Select(x =>
            new EmployeeDto(
                x.Id,
                x.OrganizationId,
                x.FullName,
                x.Email ?? string.Empty,
                x.IsActive,
                rolesLookup[x.Id].OrderBy(r => r).ToArray(),
                x.CreatedAtUtc
            ))
            .ToList();

        return new EmployeeListResult(
            EmployeeOperationStatus.Success,
            new PagedResult<EmployeeDto>(
                items,
                page,
                pageSize,
                totalCount));
    }

    // UPDATE EMPLOYEE ROLE

    public async Task<EmployeeResult> UpdateRoleAsync(
        Guid id,
        UpdateEmployeeRoleDto request,
        CancellationToken cancellationToken = default)
    {
        var organizationId = _currentTenant.OrganizationId;
        var userId = _currentTenant.UserId;

        // Validate tenant context

        if (organizationId == null || userId == null)
        {
            return new EmployeeResult(
                EmployeeOperationStatus.Unauthorized);
        }

        // Prevent changing own role

        if (id == userId.Value)
        {
            return new EmployeeResult(
                EmployeeOperationStatus.Forbidden,
                Message: "You cannot change your own role.");
        }

        // Validate requested role

        var selectedRole = AllowedEmployeeRoles
            .FirstOrDefault(x =>
                string.Equals(
                    x,
                    request.Role?.Trim(),
                    StringComparison.OrdinalIgnoreCase));



        if (selectedRole == null)
        {
            return new EmployeeResult(
                EmployeeOperationStatus.InvalidRequest,
                Message: "Invalid employee role.");
        }

        try
        {
            // Start transaction

            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable,
                    cancellationToken);

            // Verify owner permissions

            var accessError = await ValidateOwnerAsync(
                organizationId.Value,
                userId.Value,
                cancellationToken);

            if (accessError != null)
            {
                return new EmployeeResult(
                    accessError.Value);
            }

            // Retrieve employee

            var employee = await _context.Users
                .FirstOrDefaultAsync(
                    x => x.Id == id &&
                         x.OrganizationId == organizationId.Value,
                    cancellationToken);

            if (employee.IsInvitationPending)
            {
                return new EmployeeResult(
                    EmployeeOperationStatus.Conflict,
                    Message: "Employee must accept the invitation first.");
            }
            if (employee == null)
            {
                return new EmployeeResult(
                    EmployeeOperationStatus.NotFound);
            }

            // Retrieve existing roles

            var currentRoles =
                await _userManager.GetRolesAsync(employee);

            // Protect organization owner

            if (currentRoles.Contains(
                AppRoles.Owner,
                StringComparer.OrdinalIgnoreCase))
            {
                return new EmployeeResult(
                    EmployeeOperationStatus.Forbidden,
                    Message: "The owner role cannot be modified.");
            }

            // Verify requested role exists

            if (!await _roleManager.RoleExistsAsync(
                selectedRole))
            {
                return new EmployeeResult(
                    EmployeeOperationStatus.RoleUnavailable,
                    Message: "The requested role is unavailable.");
            }

            // Employee already has the requested role

            if (currentRoles.Count == 1 &&
                currentRoles.Contains(
                    selectedRole,
                    StringComparer.OrdinalIgnoreCase))
            {
                return new EmployeeResult(
                    EmployeeOperationStatus.Success,
                    MapToDto(employee, currentRoles.ToArray()));
            }

            // Identify roles that must be removed

            var rolesToRemove = currentRoles
                .Where(x => !string.Equals(
                    x,
                    selectedRole,
                    StringComparison.OrdinalIgnoreCase))
                .ToArray();

            // Remove previous roles

            if (rolesToRemove.Length > 0)
            {
                var removeResult =
                    await _userManager.RemoveFromRolesAsync(
                        employee,
                        rolesToRemove);

                if (!removeResult.Succeeded)
                {
                    return new EmployeeResult(
                        EmployeeOperationStatus.Conflict,
                        Message: "Previous roles could not be removed.");
                }
            }

            // Assign new role

            if (!currentRoles.Contains(
                selectedRole,
                StringComparer.OrdinalIgnoreCase))
            {
                var addResult =
                    await _userManager.AddToRoleAsync(
                        employee,
                        selectedRole);

                if (!addResult.Succeeded)
                {
                    return new EmployeeResult(
                        EmployeeOperationStatus.Conflict,
                        Message: "The new role could not be assigned.");
                }
            }

            // Invalidate all previously issued access tokens

            employee.TokenVersion = Guid.NewGuid();

            var versionResult =
                await _userManager.UpdateAsync(employee);

            if (!versionResult.Succeeded)
            {
                return new EmployeeResult(
                    EmployeeOperationStatus.Conflict,
                    Message: "Employee token version could not be updated.");
            }

            var previousRole = currentRoles.Count switch
            {
                0 => "None",

                1 => AllowedEmployeeRoles.FirstOrDefault(
                    x => string.Equals(
                        x,
                        currentRoles[0],
                        StringComparison.OrdinalIgnoreCase))
                    ?? "Other",

                _ => "Multiple"
            };

            _context.AddEmployeeSecurityAudit(
                organizationId.Value,
                userId.Value,
                employee.Id,
                AuditAction.RoleChanged,
                previousStatus: previousRole,
                newStatus: selectedRole);
            _context.AddNotification(
                organizationId.Value,
                employee.Id,
                NotificationType.EmployeeRoleChanged,
                "Your role has changed",
                $"Your organization role has been changed to {selectedRole}.",
                entityType: "Employee",
                entityId: employee.Id);


            await _context.SaveChangesAsync(
                cancellationToken);

            // Commit all changes

            await transaction.CommitAsync(
                cancellationToken);

            return new EmployeeResult(
                EmployeeOperationStatus.Success,
                MapToDto(
                    employee,
                    new[] { selectedRole }));
        }
        catch (DbUpdateConcurrencyException)
        {
            return EmployeeConflict();
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException
            { Number: 2601 or 2627 or 1205 })
        {
            return EmployeeConflict();
        }
        catch (SqlException ex)
            when (ex.Number is 2601 or 2627 or 1205)
        {
            return EmployeeConflict();
        }
    }

    // UPDATE EMPLOYEE STATUS

    public async Task<EmployeeResult> UpdateStatusAsync(
        Guid id,
        UpdateEmployeeStatusDto request,
        CancellationToken cancellationToken = default)
    {
        var organizationId = _currentTenant.OrganizationId;
        var userId = _currentTenant.UserId;

        // Validate tenant context

        if (organizationId == null || userId == null)
        {
            return new EmployeeResult(
                EmployeeOperationStatus.Unauthorized);
        }

        // Validate request

        if (!request.IsActive.HasValue)
        {
            return new EmployeeResult(
                EmployeeOperationStatus.InvalidRequest,
                Message: "Employee status is required.");
        }

        // Prevent changing own status

        if (id == userId.Value)
        {
            return new EmployeeResult(
                EmployeeOperationStatus.Forbidden,
                Message: "You cannot change your own account status.");
        }

        try
        {
            // Start transaction

            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable,
                    cancellationToken);

            // Validate owner permissions

            var accessError = await ValidateOwnerAsync(
                organizationId.Value,
                userId.Value,
                cancellationToken);

            if (accessError != null)
            {
                return new EmployeeResult(
                    accessError.Value);
            }

            // Retrieve employee

            var employee = await _context.Users
                .FirstOrDefaultAsync(
                    x => x.Id == id &&
                         x.OrganizationId == organizationId.Value,
                    cancellationToken);

            if (employee == null)
            {
                return new EmployeeResult(
                    EmployeeOperationStatus.NotFound);
            }

            // Retrieve current roles

            var roles = await _userManager.GetRolesAsync(
                employee);

            // Protect organization owner

            if (roles.Contains(
                AppRoles.Owner,
                StringComparer.OrdinalIgnoreCase))
            {
                return new EmployeeResult(
                    EmployeeOperationStatus.Forbidden,
                    Message: "Owner account status cannot be modified.");
            }

            // Already in requested status

            if (employee.IsActive == request.IsActive.Value)
            {
                return new EmployeeResult(
                    EmployeeOperationStatus.Success,
                    MapToDto(employee, roles.ToArray()));
            }

            // Update employee status

            employee.IsActive = request.IsActive.Value;

            // Invalidate previous JWTs

            employee.TokenVersion = Guid.NewGuid();
            // Save employee using ASP.NET Core Identity

            var result = await _userManager.UpdateAsync(
                employee);

            if (!result.Succeeded)
            {
                if (result.Errors.Any(
                    x => x.Code == "ConcurrencyFailure"))
                {
                    return EmployeeConflict();
                }

                return new EmployeeResult(
                    EmployeeOperationStatus.InvalidRequest,
                    Message: "Employee status could not be updated.");
            }

            // Commit transaction

            await transaction.CommitAsync(
                cancellationToken);

            return new EmployeeResult(
                EmployeeOperationStatus.Success,
                MapToDto(employee, roles.ToArray()));
        }
        catch (DbUpdateConcurrencyException)
        {
            return EmployeeConflict();
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException
            { Number: 1205 })
        {
            return EmployeeConflict();
        }
        catch (SqlException ex)
            when (ex.Number == 1205)
        {
            return EmployeeConflict();
        }
    }
    private static string GetInvitationPurpose(
    ApplicationUser employee)
    {
        return $"RentHub.EmployeeInvitation:{employee.TokenVersion:D}";
    }

    private async Task<string> GenerateInvitationTokenAsync(
        ApplicationUser employee)
    {
        return await _userManager.GenerateUserTokenAsync(
            employee,
            TokenOptions.DefaultProvider,
            GetInvitationPurpose(employee));
    }

    private async Task<bool> SendInvitationAsync(
        ApplicationUser employee,
        string token,
        CancellationToken cancellationToken)
    {
        var body =
            $"Hello {employee.FullName},\n\n" +
            "You have been invited to join RentHub.\n\n" +
            $"Invitation token:\n{token}\n\n" +
            "Use this token to create your password " +
            "within 30 minutes.";

        try
        {
            await _emailSender.SendAsync(
                employee.Email!,
                "RentHub Employee Invitation",
                body,
                cancellationToken);

            return true;
        }
        catch (Exception ex)
            when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(
                "Employee invitation email delivery failed.");

            return false;
        }
    }
    // INVITE EMPLOYEE

    public async Task<EmployeeResult> InviteAsync(
        InviteEmployeeDto request,
        CancellationToken cancellationToken = default)
    {
        var organizationId = _currentTenant.OrganizationId;
        var userId = _currentTenant.UserId;

        if (organizationId == null || userId == null)
        {
            return new EmployeeResult(
                EmployeeOperationStatus.Unauthorized);
        }

        // Validate requested role

        var role = AllowedEmployeeRoles.FirstOrDefault(
            x => string.Equals(
                x,
                request.Role?.Trim(),
                StringComparison.OrdinalIgnoreCase));

        if (role == null)
        {
            return InvalidRequest("Invalid employee role.");
        }

        if (string.IsNullOrWhiteSpace(request.FullName) ||
            string.IsNullOrWhiteSpace(request.Email))
        {
            return InvalidRequest(
                "Full name and email are required.");
        }

        var email = request.Email.Trim();

        try
        {
            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable,
                    cancellationToken);

            // Validate owner

            var accessError = await ValidateOwnerAsync(
                organizationId.Value,
                userId.Value,
                cancellationToken);

            if (accessError != null)
            {
                return new EmployeeResult(
                    accessError.Value);
            }

            // Check existing account

            var existingUser =
                await _userManager.FindByEmailAsync(email);

            if (existingUser != null)
            {
                return DuplicateAccount();
            }

            // Validate role

            if (!await _roleManager.RoleExistsAsync(role))
            {
                return new EmployeeResult(
                    EmployeeOperationStatus.RoleUnavailable,
                    Message: "Requested role is unavailable.");
            }

            // Create employee without password

            var employee = new ApplicationUser
            {
                Id = Guid.NewGuid(),
                OrganizationId = organizationId.Value,
                FullName = request.FullName.Trim(),
                Email = email,
                UserName = email,
                EmailConfirmed = false,
                IsActive = false,
                IsInvitationPending = true,
                TokenVersion = Guid.NewGuid()
            };

            var createResult =
                await _userManager.CreateAsync(employee);

            if (!createResult.Succeeded)
            {
                if (createResult.Errors.Any(x =>
                    x.Code == "DuplicateEmail" ||
                    x.Code == "DuplicateUserName"))
                {
                    return DuplicateAccount();
                }

                return new EmployeeResult(
                    EmployeeOperationStatus.InvalidRequest,
                    Message: "Employee could not be created.");
            }

            // Assign role

            var roleResult =
                await _userManager.AddToRoleAsync(
                    employee, role);

            if (!roleResult.Succeeded)
            {
                return EmployeeConflict();
            }

            // Generate invitation token

            var token =
                await GenerateInvitationTokenAsync(employee);

            _context.AddEmployeeSecurityAudit(
                    organizationId.Value,
                    userId.Value,
                    employee.Id,
                    AuditAction.EmployeeInvited,
                    newStatus: "PendingInvitation");

            await _context.SaveChangesAsync(
                cancellationToken);

            // Commit account creation

            await transaction.CommitAsync(
                cancellationToken);

            // Send email after database commit

            var delivered = await SendInvitationAsync(
                employee,
                token,
                cancellationToken);

            return new EmployeeResult(
                EmployeeOperationStatus.Success,
                MapToDto(employee, new[] { role }),
                Message: delivered
                    ? "Invitation sent successfully."
                    : "Account created, but email delivery failed. Please resend the invitation.");
        }
        catch (DbUpdateConcurrencyException)
        {
            return EmployeeConflict();
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException
            { Number: 2601 or 2627 or 1205 })
        {
            return EmployeeConflict();
        }
        catch (SqlException ex)
            when (ex.Number is 2601 or 2627 or 1205)
        {
            return EmployeeConflict();
        }
    }
    // RESEND INVITATION

    public async Task<EmployeeResult> ResendInvitationAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var organizationId = _currentTenant.OrganizationId;
        var userId = _currentTenant.UserId;

        if (organizationId == null || userId == null)
        {
            return new EmployeeResult(
                EmployeeOperationStatus.Unauthorized);
        }

        try
        {
            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable,
                    cancellationToken);

            var accessError = await ValidateOwnerAsync(
                organizationId.Value,
                userId.Value,
                cancellationToken);

            if (accessError != null)
            {
                return new EmployeeResult(
                    accessError.Value);
            }

            var employee = await _context.Users
                .FirstOrDefaultAsync(
                    x => x.Id == id &&
                         x.OrganizationId == organizationId.Value,
                    cancellationToken);

            if (employee == null)
            {
                return new EmployeeResult(
                    EmployeeOperationStatus.NotFound);
            }

            if (!employee.IsInvitationPending ||
                employee.IsActive ||
                employee.EmailConfirmed ||
                employee.PasswordHash != null ||
                employee.Email == null)
            {
                return new EmployeeResult(
                    EmployeeOperationStatus.Conflict,
                    Message: "Employee has no pending invitation.");
            }

            var roles =
                await _userManager.GetRolesAsync(employee);

            if (roles.Count != 1 ||
                !AllowedEmployeeRoles.Contains(
                    roles[0],
                    StringComparer.OrdinalIgnoreCase))
            {
                return new EmployeeResult(
                    EmployeeOperationStatus.Conflict,
                    Message: "Invalid employee role.");
            }

            // Invalidate previous invitation

            employee.TokenVersion = Guid.NewGuid();

            var updateResult =
                await _userManager.UpdateAsync(employee);

            if (!updateResult.Succeeded)
            {
                return EmployeeConflict();
            }

            // Generate new token

            var token =
                await GenerateInvitationTokenAsync(employee);

            _context.AddEmployeeSecurityAudit(
                organizationId.Value,
                userId.Value,
                employee.Id,
                AuditAction.InvitationResent);

            await _context.SaveChangesAsync(
                cancellationToken);

            await transaction.CommitAsync(
                cancellationToken);

            var delivered = await SendInvitationAsync(
                employee,
                token,
                cancellationToken);

            return new EmployeeResult(
                EmployeeOperationStatus.Success,
                MapToDto(employee, roles.ToArray()),
                Message: delivered
                    ? "Invitation resent successfully."
                    : "Email delivery failed. Please try again.");
        }
        catch (DbUpdateConcurrencyException)
        {
            return EmployeeConflict();
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException
            { Number: 1205 })
        {
            return EmployeeConflict();
        }
        catch (SqlException ex)
            when (ex.Number == 1205)
        {
            return EmployeeConflict();
        }
    }
    // ACCEPT EMPLOYEE INVITATION

    public async Task<bool> AcceptInvitationAsync(
        AcceptInvitationDto request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable,
                    cancellationToken);

            // Find employee

            var employee =
                await _userManager.FindByEmailAsync(
                    request.Email.Trim());

            if (employee == null ||
                !employee.IsInvitationPending ||
                employee.IsActive ||
                employee.EmailConfirmed ||
                employee.PasswordHash != null)
            {
                return false;
            }

            // Verify organization

            var organizationActive =
                await _context.Organizations.AnyAsync(
                    x => x.Id == employee.OrganizationId &&
                         x.IsActive,
                    cancellationToken);

            if (!organizationActive)
            {
                return false;
            }

            // Validate assigned role

            var roles =
                await _userManager.GetRolesAsync(employee);

            if (roles.Count != 1 ||
                !AllowedEmployeeRoles.Contains(
                    roles[0],
                    StringComparer.OrdinalIgnoreCase))
            {
                return false;
            }

            // Validate invitation token

            var validToken =
                await _userManager.VerifyUserTokenAsync(
                    employee,
                    TokenOptions.DefaultProvider,
                    GetInvitationPurpose(employee),
                    request.Token);

            if (!validToken)
            {
                return false;
            }

            // Set employee password

            var passwordResult =
                await _userManager.AddPasswordAsync(
                    employee,
                    request.Password);

            if (!passwordResult.Succeeded)
            {
                return false;
            }

            // Activate employee

            employee.EmailConfirmed = true;
            employee.IsActive = true;
            employee.IsInvitationPending = false;

            // Invalidate invitation token

            employee.TokenVersion = Guid.NewGuid();

            var updateResult =
                await _userManager.UpdateAsync(employee);

            if (!updateResult.Succeeded)
            {
                return false;
            }

            _context.AddEmployeeSecurityAudit(
                    employee.OrganizationId,
                    employee.Id,
                    employee.Id,
                    AuditAction.InvitationAccepted,
                    previousStatus: "PendingInvitation",
                    newStatus: "Active");

            await _context.SaveChangesAsync(
                cancellationToken);

            // Commit all changes

            await transaction.CommitAsync(
                cancellationToken);

            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException
            { Number: 1205 })
        {
            return false;
        }
        catch (SqlException ex)
            when (ex.Number == 1205)
        {
            return false;
        }
    }
}