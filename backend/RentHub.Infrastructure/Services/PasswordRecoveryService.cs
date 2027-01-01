using System.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using RentHub.Application.DTOs.Auth;
using RentHub.Application.Interfaces;
using RentHub.Infrastructure.Data;
using RentHub.Infrastructure.Identity;
using RentHub.Domain.Enums;

namespace RentHub.Infrastructure.Services;

public class PasswordRecoveryService : IPasswordRecoveryService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RentHubDbContext _context;
    private readonly IAccountEmailSender _emailSender;
    private readonly ILogger<PasswordRecoveryService> _logger;

    public PasswordRecoveryService(
        UserManager<ApplicationUser> userManager,
        RentHubDbContext context,
        IAccountEmailSender emailSender,
        ILogger<PasswordRecoveryService> logger)
    {
        _userManager = userManager;
        _context = context;
        _emailSender = emailSender;
        _logger = logger;
    }

    // REQUEST PASSWORD RESET

    public async Task RequestAsync(
        ForgotPasswordDto request,
        CancellationToken cancellationToken = default)
    {
        var email = request.Email.Trim();

        // Find user

        var user = await _userManager.FindByEmailAsync(
            email);

        if (user == null ||
            !user.IsActive ||
            !user.EmailConfirmed ||
            user.Email == null)
        {
            return;
        }

        // Verify organization is active

        var organizationActive =
            await _context.Organizations.AnyAsync(
                x => x.Id == user.OrganizationId &&
                     x.IsActive,
                cancellationToken);

        if (!organizationActive)
        {
            return;
        }

        // Generate reset token

        var token =
            await _userManager.GeneratePasswordResetTokenAsync(
                user);

        // Create email message

        var body =
            $"Hello {user.FullName},\n\n" +
            "A password reset was requested for your " +
            "RentHub account.\n\n" +
            $"Reset token:\n{token}\n\n" +
            "This token expires in 30 minutes.\n\n" +
            "If you did not request a password reset, " +
            "ignore this email.";

        // Send email

        try
        {
            await _emailSender.SendAsync(
                user.Email,
                "RentHub Password Reset",
                body,
                cancellationToken);
        }
        catch (Exception ex)
            when (ex is not OperationCanceledException)
        {
            // Never log the password reset token

            _logger.LogWarning(
                "Password reset email delivery failed.");
        }
    }

    // RESET PASSWORD

    public async Task<bool> ResetAsync(
        ResetPasswordDto request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable,
                    cancellationToken);

            // Find user

            var user = await _userManager.FindByEmailAsync(
                request.Email.Trim());

            if (user == null ||
                !user.IsActive ||
                !user.EmailConfirmed)
            {
                return false;
            }

            // Verify organization

            var organizationActive =
                await _context.Organizations.AnyAsync(
                    x => x.Id == user.OrganizationId &&
                         x.IsActive,
                    cancellationToken);

            if (!organizationActive)
            {
                return false;
            }

            // Validate token and reset password

            var resetResult =
                await _userManager.ResetPasswordAsync(
                    user,
                    request.Token,
                    request.NewPassword);

            if (!resetResult.Succeeded)
            {
                return false;
            }

            // Revoke previously issued JWTs

            user.TokenVersion = Guid.NewGuid();

            var updateResult =
                await _userManager.UpdateAsync(user);

            if (!updateResult.Succeeded)
            {
                return false;
            }


            _context.AddEmployeeSecurityAudit(
                user.OrganizationId,
                user.Id,
                user.Id,
                AuditAction.PasswordReset);

            await _context.SaveChangesAsync(
                cancellationToken);
            // Commit password and token changes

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