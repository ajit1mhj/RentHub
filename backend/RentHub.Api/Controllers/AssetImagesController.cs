using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RentHub.Application.Common;
using RentHub.Application.DTOs.Assets;
using RentHub.Application.Interfaces;

namespace RentHub.Api.Controllers;

[ApiController]
[Route("api/assets/{assetId:guid}/images")]
[Authorize(Roles = AppRoles.Owner + "," +
                   AppRoles.Manager + "," +
                   AppRoles.Staff + "," +
                   AppRoles.Accountant)]
public class AssetImagesController : ControllerBase
{
    private readonly IAssetImageService _imageService;

    public AssetImagesController(
        IAssetImageService imageService)
    {
        _imageService = imageService;
    }

    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    [Authorize(Roles = AppRoles.Owner + "," + AppRoles.Manager)]
    public async Task<IActionResult> Upload(
        Guid assetId,
        [FromForm] IFormFile? file,
        CancellationToken cancellationToken)
    {
        if (file == null || file.Length == 0)
        {
            return BadRequest(new
            {
                message = "Please select an image."
            });
        }

        if (file.Length > 5 * 1024 * 1024)
        {
            return BadRequest(new
            {
                message = "Image size must not exceed 5 MB."
            });
        }
        await using var stream = file.OpenReadStream();

        var result = await _imageService.UploadAsync(
            assetId,
            stream,
            cancellationToken);

        return result.Status switch
        {
            ImageUploadStatus.Success => CreatedAtAction(
                nameof(GetImage),
                new
                {
                    assetId,
                    imageId = result.Image!.Id
                },
                result.Image),

            ImageUploadStatus.AssetNotFound => NotFound(),

            ImageUploadStatus.InvalidImage => BadRequest(new
            {
                Message = "Only JPEG and PNG images are supported."
            }),

            ImageUploadStatus.Conflict => Conflict(new
            {
                Message = "Image upload conflict. Refresh and try again."
            }),

            _ => StatusCode(500)
        };
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(
        Guid assetId,
        CancellationToken cancellationToken)
    {
        var images = await _imageService.GetAllAsync(
            assetId, cancellationToken);

        if (images == null)
            return NotFound();

        return Ok(images);
    }

    [HttpGet("{imageId:guid}")]
    public async Task<IActionResult> GetImage(
        Guid assetId,
        Guid imageId,
        CancellationToken cancellationToken)
    {
        var image = await _imageService.GetFileAsync(
            assetId, imageId, cancellationToken);

        if (image == null)
            return NotFound();

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Cache-Control"] = "private, no-store";

        return File(image.Content, image.ContentType);
    }
    [HttpPatch("{imageId:guid}/primary")]
    [Authorize(Roles = AppRoles.Owner + "," + AppRoles.Manager)]
    public async Task<IActionResult> SetPrimary(
    Guid assetId,
    Guid imageId,
    CancellationToken cancellationToken)
    {
        var result = await _imageService.SetPrimaryAsync(
            assetId,
            imageId,
            cancellationToken);

        return result switch
        {
            ImageMutationStatus.Success => NoContent(),

            ImageMutationStatus.NotFound => NotFound(),

            ImageMutationStatus.Conflict => Conflict(new
            {
                Message = "Image update conflict. Please try again."
            }),

            _ => StatusCode(500)
        };
    }
    [HttpDelete("{imageId:guid}")]
    [Authorize(Roles = AppRoles.Owner + "," + AppRoles.Manager)]
    public async Task<IActionResult> Delete(
    Guid assetId,
    Guid imageId,
    CancellationToken cancellationToken)
    {
        var result = await _imageService.DeleteAsync(
            assetId,
            imageId,
            cancellationToken);

        return result switch
        {
            ImageMutationStatus.Success => NoContent(),

            ImageMutationStatus.NotFound => NotFound(),

            ImageMutationStatus.Conflict => Conflict(new
            {
                Message = "Image deletion conflict. Please try again."
            }),

            _ => StatusCode(500)
        };
    }
}