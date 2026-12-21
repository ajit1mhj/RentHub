using System;
using System.Collections.Generic;
using System.Text;
using RentHub.Application.Common;
using RentHub.Application.DTOs.Reservations;

namespace RentHub.Application.Interfaces;

public interface IAssetAvailabilityService
{
    Task<PagedResult<AvailableAssetDto>> GetAvailableAsync(
        AvailabilityQueryDto query,
        CancellationToken cancellationToken = default);
}