using System;
using System.Collections.Generic;
using System.Text;
namespace RentHub.Application.Interfaces;

public interface IOverdueRentalAlertService
{
    Task<int> RunAsync(
        DateOnly today,
        CancellationToken cancellationToken = default);
}