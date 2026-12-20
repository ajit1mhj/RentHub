using System;
using System.Collections.Generic;
using System.Text;
using RentHub.Application.DTOs.Assets;

namespace RentHub.Application.Interfaces;

public interface IAssetImageService
{
    Task<ImageUploadResult> UploadAsync(
        Guid assetId,
        Stream content,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AssetImageDto>?> GetAllAsync(
        Guid assetId,
        CancellationToken cancellationToken = default);

    Task<AssetImageFile?> GetFileAsync(
        Guid assetId,
        Guid imageId,
        CancellationToken cancellationToken = default);
    Task<ImageMutationStatus> SetPrimaryAsync(
    Guid assetId,
    Guid imageId,
    CancellationToken cancellationToken = default);

    Task<ImageMutationStatus> DeleteAsync(
        Guid assetId,
        Guid imageId,
        CancellationToken cancellationToken = default);
}