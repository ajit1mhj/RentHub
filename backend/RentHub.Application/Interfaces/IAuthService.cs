using RentHub.Application.DTOs.Auth;

namespace RentHub.Application.Interfaces;

public interface IAuthService
{
    Task<RegisterResult> RegisterAsync(
        RegisterDto request,
        CancellationToken cancellationToken = default);
    Task<LoginResult?> LoginAsync(
       LoginDto request,
       CancellationToken cancellationToken = default);
}