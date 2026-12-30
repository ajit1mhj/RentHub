using System;
using System.Collections.Generic;
using System.Text;
using RentHub.Application.DTOs.Auth;

namespace RentHub.Application.Interfaces;

public interface IPasswordRecoveryService
{
    Task RequestAsync(
        ForgotPasswordDto request,
        CancellationToken cancellationToken = default);

    Task<bool> ResetAsync(
        ResetPasswordDto request,
        CancellationToken cancellationToken = default);
}