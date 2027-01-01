using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using RentHub.Application.Common;
using RentHub.Application.DTOs.Auth;
using RentHub.Application.Interfaces;
using RentHub.Domain.Entities;
using RentHub.Domain.Enums;
using RentHub.Infrastructure.Data;
using RentHub.Infrastructure.Identity;

namespace RentHub.Infrastructure.Services;

public class AuthService : IAuthService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RentHubDbContext _context;
    private readonly SignInManager<ApplicationUser> _signInManager;

    public AuthService(
        UserManager<ApplicationUser> userManager,
        RentHubDbContext context,
        SignInManager<ApplicationUser> signInManager)
    {
        _userManager = userManager;
        _context = context;
        _signInManager = signInManager;
    }

    // User registration
    public async Task<RegisterResult> RegisterAsync(
        RegisterDto request,
        CancellationToken cancellationToken = default)
    {
        var email = request.Email.Trim();

        var existingUser =
            await _userManager.FindByEmailAsync(email);

        if (existingUser != null)
        {
            return new RegisterResult(
                false,
                new[] { "Registration could not be completed." });
        }

        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                cancellationToken);

        try
        {
            // Create organization
            var organization = new Organization
            {
                Id = Guid.NewGuid(),
                Name = request.OrganizationName.Trim(),
                Email = email
            };

            _context.Organizations.Add(organization);

            await _context.SaveChangesAsync(cancellationToken);

            // Create user
            var user = new ApplicationUser
            {
                Id = Guid.NewGuid(),
                FullName = request.FullName.Trim(),
                Email = email,
                UserName = email,
                OrganizationId = organization.Id
            };

            var result = await _userManager.CreateAsync(
                user, request.Password);

            if (!result.Succeeded)
            {
                return new RegisterResult(
                    false,
                    result.Errors
                        .Select(x => x.Description)
                        .ToArray());
            }

            // Assign owner role
            var roleResult = await _userManager.AddToRoleAsync(
                user, AppRoles.Owner);

            if (!roleResult.Succeeded)
            {
                return new RegisterResult(
                    false,
                    new[] { "Role assignment failed." });
            }

            await transaction.CommitAsync(cancellationToken);

            return new RegisterResult(
                true,
                Array.Empty<string>(),
                user.Id,
                organization.Id);
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException
            { Number: 2601 or 2627 })
        {
            return new RegisterResult(
                false,
                new[] { "Registration could not be completed." });
        }
    } // RegisterAsync ends here

    // User login
    public async Task<LoginResult?> LoginAsync(
        LoginDto request,
        CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByEmailAsync(
            request.Email.Trim());

        if (user == null ||
      !user.IsActive ||
      user.IsInvitationPending ||
      user.TwoFactorEnabled)
        {
            return null;
        }

        var organizationActive =
            await _context.Organizations.AnyAsync(
                x => x.Id == user.OrganizationId && x.IsActive,
                cancellationToken);

        if (!organizationActive)
        {
            return null;
        }

        var result = await _signInManager.CheckPasswordSignInAsync(
            user,
            request.Password,
            lockoutOnFailure: true);

        if (!result.Succeeded)
        {
            return null;
        }

        var roles = await _userManager.GetRolesAsync(user);


        _context.AddEmployeeSecurityAudit(
                user.OrganizationId,
                user.Id,
                user.Id,
                AuditAction.LoginAuthenticated);

        await _context.SaveChangesAsync(
            cancellationToken);

        return new LoginResult(
            user.Id,
            user.OrganizationId,
            user.FullName,
            user.Email!,
            roles.ToArray(),
            user.TokenVersion
            );


    } // LoginAsync ends here


} // AuthService ends here