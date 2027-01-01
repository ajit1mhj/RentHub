using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RentHub.Application.DTOs.Auth;
using RentHub.Application.Interfaces;
using RentHub.Api.Services;
namespace RentHub.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly IWebHostEnvironment _environment;

    public AuthController(
        IAuthService authService,
        IWebHostEnvironment environment)
    {
        _authService = authService;
        _environment = environment;
    }

    [AllowAnonymous]
    [HttpPost("register")]
    public async Task<IActionResult> Register(
        RegisterDto request,
        CancellationToken cancellationToken)
    {
        if (!_environment.IsDevelopment())
            return NotFound();

        var result = await _authService.RegisterAsync(
            request, cancellationToken);

        if (!result.Succeeded)
        {
            return BadRequest(result);
        }

        return StatusCode(201, result);
    }
    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<IActionResult> Login(
    LoginDto request,
    [FromServices] JwtTokenService jwtTokenService,
    [FromServices] ILogger<AuthController> logger,
    CancellationToken cancellationToken)
    {
        if (!_environment.IsDevelopment())
            return NotFound();

        var result = await _authService.LoginAsync(
            request, cancellationToken);

        if (result == null)
        {
            logger.LogWarning(
                "Authentication rejected. TraceId: {TraceId}",
                HttpContext.TraceIdentifier);

            return Unauthorized(new
            {
                message = "Invalid email or password."
            });
        }

        return Ok(jwtTokenService.GenerateToken(result));
    }
    [Authorize]
    [HttpGet("me")]
    public IActionResult Me()
    {
        return Ok(new
        {
            UserId = User.FindFirst("sub")?.Value,
            FullName = User.Identity?.Name,
            OrganizationId =
                User.FindFirst("organizationId")?.Value,
            Roles = User.FindAll("role")
                .Select(x => x.Value)
        });
    }
}