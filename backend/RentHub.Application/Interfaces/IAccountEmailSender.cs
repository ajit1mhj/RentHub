using System;
using System.Collections.Generic;
using System.Text;
namespace RentHub.Application.Interfaces;

public interface IAccountEmailSender
{
    Task SendAsync(
        string email,
        string subject,
        string body,
        CancellationToken cancellationToken = default);
}