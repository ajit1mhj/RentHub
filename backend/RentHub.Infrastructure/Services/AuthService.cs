using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using RentHub.Application.Common;
using RentHub.Application.DTOs.Auth;
using RentHub.Application.Interfaces;
using RentHub.Domain.Entities;
using RentHub.Infrastructure.Data;
using RentHub.Infrastructure.Identity;

namespace RentHub.Infrastructure.Services;

public class AuthService : IAuthService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RentHubDbContext _context;

    public AuthService(
        UserManager<ApplicationUser> userManager,
        RentHubDbContext context)
    {
        _userManager = userManager;
        _context = context;
    }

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

            // Commit all database changes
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
    }
}