using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RentHub.Application.Common;
using RentHub.Application.DTOs.Assets;
using RentHub.Application.Interfaces;

namespace RentHub.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = AppRoles.Owner + "," +
                   AppRoles.Manager + "," +
                   AppRoles.Staff + "," +
                   AppRoles.Accountant)]
public class AssetsController : ControllerBase
{
    private readonly IAssetService _assetService;

    public AssetsController(IAssetService assetService)
    {
        _assetService = assetService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] AssetQueryDto query,
        CancellationToken cancellationToken)
    {
        var result = await _assetService
            .GetAllAsync(query, cancellationToken);

        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var asset = await _assetService
            .GetByIdAsync(id, cancellationToken);

        if (asset == null)
            return NotFound();

        return Ok(asset);
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Owner + "," + AppRoles.Manager)]
    public async Task<IActionResult> Create(
        SaveAssetDto request,
        CancellationToken cancellationToken)
    {
        var result = await _assetService
            .CreateAsync(request, cancellationToken);

        if (result.Status == AssetOperationStatus.Success)
        {
            return CreatedAtAction(
                nameof(GetById),
                new { id = result.Asset!.Id },
                result.Asset);
        }

        return HandleError(result.Status);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = AppRoles.Owner + "," + AppRoles.Manager)]
    public async Task<IActionResult> Update(
        Guid id,
        SaveAssetDto request,
        CancellationToken cancellationToken)
    {
        var result = await _assetService
            .UpdateAsync(id, request, cancellationToken);

        if (result.Status == AssetOperationStatus.Success)
            return Ok(result.Asset);

        return HandleError(result.Status);
    }

    [HttpPatch("{id:guid}/status")]
    [Authorize(Roles = AppRoles.Owner + "," + AppRoles.Manager)]
    public async Task<IActionResult> UpdateStatus(
        Guid id,
        UpdateAssetStatusDto request,
        CancellationToken cancellationToken)
    {
        var result = await _assetService.UpdateStatusAsync(
            id,
            request.Status!.Value,
            cancellationToken);

        if (result.Status == AssetOperationStatus.Success)
            return Ok(result.Asset);

        return HandleError(result.Status);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = AppRoles.Owner)]
    public async Task<IActionResult> Delete(
        Guid id,
        CancellationToken cancellationToken)
    {
        var result = await _assetService
            .DeleteAsync(id, cancellationToken);

        if (result == AssetOperationStatus.Success)
            return NoContent();

        return HandleError(result);
    }

    private IActionResult HandleError(
        AssetOperationStatus status)
    {
        return status switch
        {
            AssetOperationStatus.NotFound =>
                NotFound(),

            AssetOperationStatus.DuplicateCode =>
                Conflict(new
                {
                    Message = "Asset code already exists."
                }),

            AssetOperationStatus.InvalidBranch =>
                BadRequest(new
                {
                    Message = "Invalid branch."
                }),

            AssetOperationStatus.InvalidCategory =>
                BadRequest(new
                {
                    Message = "Invalid category."
                }),

            AssetOperationStatus.InvalidReference =>
                Conflict(new
                {
                    Message = "A related record is no longer available."
                }),

            AssetOperationStatus.InUse =>
                Conflict(new
                {
                    Message = "Asset cannot be deleted because it is in use."
                }),

            _ => StatusCode(500)
        };
    }
}