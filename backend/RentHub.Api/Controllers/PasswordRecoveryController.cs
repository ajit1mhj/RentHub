using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RentHub.Application.DTOs.Auth;
using RentHub.Application.Interfaces;
using RentHub.Application.DTOs.Employees;

namespace RentHub.Api.Controllers;

[ApiController]
[Route("api/auth")]
[AllowAnonymous]
[EnableRateLimiting("AccountRecovery")]
[ResponseCache(
    NoStore = true,
    Location = ResponseCacheLocation.None)]
public class PasswordRecoveryController : ControllerBase
{
    private readonly IPasswordRecoveryService _service;
    private readonly IWebHostEnvironment _environment;
    private readonly IEmployeeService _employeeService;

    public PasswordRecoveryController(
    IPasswordRecoveryService service,
    IWebHostEnvironment environment,
    IEmployeeService employeeService)
    {
        _service = service;
        _environment = environment;
        _employeeService = employeeService;
    }

    // POST: api/auth/forgot-password

    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword(
        ForgotPasswordDto request,
        CancellationToken cancellationToken)
    {
        if (!_environment.IsDevelopment())
        {
            return StatusCode(503);
        }

        await _service.RequestAsync(
            request,
            cancellationToken);

        return Accepted(new
        {
            message =
                "If the account is eligible, password " +
                "reset instructions will be sent."
        });
    }

    // POST: api/auth/reset-password

    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(
        ResetPasswordDto request,
        CancellationToken cancellationToken)
    {
        if (!_environment.IsDevelopment())
        {
            return StatusCode(503);
        }

        var succeeded = await _service.ResetAsync(
            request,
            cancellationToken);

        if (!succeeded)
        {
            return BadRequest(new
            {
                message =
                    "Invalid or expired reset token, or " +
                    "password requirements were not met."
            });
        }

        return Ok(new
        {
            message = "Password reset successfully."
        });
    }

    // POST: api/auth/accept-invitation

    [HttpPost("accept-invitation")]
    public async Task<IActionResult> AcceptInvitation(
        AcceptInvitationDto request,
        CancellationToken cancellationToken)
    {
        if (!_environment.IsDevelopment())
        {
            return StatusCode(503);
        }

        var succeeded =
            await _employeeService.AcceptInvitationAsync(
                request,
                cancellationToken);

        if (!succeeded)
        {
            return BadRequest(new
            {
                message =
                    "Invalid or expired invitation, or " +
                    "password requirements were not met."
            });
        }

        return Ok(new
        {
            message = "Invitation accepted successfully."
        });
    }
}