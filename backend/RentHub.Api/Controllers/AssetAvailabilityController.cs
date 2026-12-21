using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using RentHub.Application.Common;
using RentHub.Application.DTOs.Reservations;
using RentHub.Application.Interfaces;

namespace RentHub.Api.Controllers;

[ApiController]
[Route("api/assets/availability")]
[Authorize(Roles =
    AppRoles.Owner + "," +
    AppRoles.Manager + "," +
    AppRoles.Staff + "," +
    AppRoles.Accountant)]
public class AssetAvailabilityController : ControllerBase
{
    private readonly IAssetAvailabilityService
        _availabilityService;

    public AssetAvailabilityController(
        IAssetAvailabilityService availabilityService)
    {
        _availabilityService = availabilityService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAvailable(
        [FromQuery] AvailabilityQueryDto query,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _availabilityService
                .GetAvailableAsync(
                    query,
                    cancellationToken);

            return Ok(result);
        }
        catch (ArgumentException ex)
            when (ex.ParamName == "query")
        {
            return BadRequest(new
            {
                message = ex.Message
            });
        }
    }
}