using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RentHub.Api.Services;
using RentHub.Application.Common;
using RentHub.Application.Interfaces;

namespace RentHub.Api.Controllers;

[ApiController]
[Route("api/assets/{assetId:guid}/qr-code")]
[Authorize(Roles =
    AppRoles.Owner + "," +
    AppRoles.Manager + "," +
    AppRoles.Staff + "," +
    AppRoles.Accountant)]
public class AssetQrCodesController : ControllerBase
{
    private readonly IAssetService _assetService;
    private readonly AssetQrCodeService _qrCodeService;

    public AssetQrCodesController(
        IAssetService assetService,
        AssetQrCodeService qrCodeService)
    {
        _assetService = assetService;
        _qrCodeService = qrCodeService;
    }

    [HttpGet]
    public async Task<IActionResult> GetQrCode(
        Guid assetId,
        CancellationToken cancellationToken)
    {
        var asset = await _assetService.GetByIdAsync(
            assetId,
            cancellationToken);

        if (asset == null)
        {
            return NotFound(new
            {
                message = "Asset not found."
            });
        }

        var qrCode = _qrCodeService.Generate(asset.Id);

        Response.Headers["Cache-Control"] = "private, no-store";

        return File(
            qrCode,
            "image/png",
            $"asset-{asset.Id}-qr.png");
    }
}