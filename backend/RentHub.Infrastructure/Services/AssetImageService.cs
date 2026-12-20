using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using RentHub.Application.DTOs.Assets;
using RentHub.Application.Interfaces;
using RentHub.Domain.Entities;
using RentHub.Infrastructure.Data;
using System.Data;
using Microsoft.Extensions.Logging;
namespace RentHub.Infrastructure.Services;

public class AssetImageService : IAssetImageService
{
    private const int MaxFileSize = 5 * 1024 * 1024;

    private readonly RentHubDbContext _context;
    private readonly ICurrentTenant _currentTenant;
    private readonly IAssetImageStorage _storage;
    private readonly ILogger<AssetImageService> _logger;
    public AssetImageService(
    RentHubDbContext context,
    ICurrentTenant currentTenant,
    IAssetImageStorage storage,
    ILogger<AssetImageService> logger)
    {
        _context = context;
        _currentTenant = currentTenant;
        _storage = storage;
        _logger = logger;
    }
    private Guid GetOrganizationId()
    {
        return _currentTenant.OrganizationId
            ?? throw new InvalidOperationException(
                "Organization context is missing.");
    }

    public async Task<ImageUploadResult> UploadAsync(
        Guid assetId,
        Stream content,
        CancellationToken cancellationToken = default)
    {
        var organizationId = GetOrganizationId();

        var assetExists = await _context.Assets.AnyAsync(
            x => x.Id == assetId &&
                 x.OrganizationId == organizationId,
            cancellationToken);

        if (!assetExists)
            return new ImageUploadResult(
                ImageUploadStatus.AssetNotFound);

        // Read the upload with a size limit
        using var memory = new MemoryStream();

        var buffer = new byte[8192];
        int bytesRead;

        while ((bytesRead = await content.ReadAsync(
            buffer.AsMemory(), cancellationToken)) > 0)
        {
            if (memory.Length + bytesRead > MaxFileSize)
                return new ImageUploadResult(
                    ImageUploadStatus.InvalidImage);

            await memory.WriteAsync(
                buffer.AsMemory(0, bytesRead),
                cancellationToken);
        }

        var data = memory.ToArray();

        // Validate image signature
        var contentType = DetectContentType(data);

        if (contentType == null)
            return new ImageUploadResult(
                ImageUploadStatus.InvalidImage);

        var hasPrimary = await _context.AssetImages.AnyAsync(
            x => x.AssetId == assetId &&
                 x.OrganizationId == organizationId &&
                 x.IsPrimary,
            cancellationToken);

        var image = new AssetImage
        {
            Id = Guid.NewGuid(),
            AssetId = assetId,
            OrganizationId = organizationId,
            StorageKey = Guid.NewGuid(),
            ContentType = contentType,
            FileSize = data.LongLength
        };

        await _storage.SaveAsync(
            image.StorageKey,
            data,
            cancellationToken);

        try
        {
            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable,
                    cancellationToken);

            image.IsPrimary = !await TenantImages(assetId)
                .AnyAsync(x => x.IsPrimary, cancellationToken);

            _context.AssetImages.Add(image);

            await _context.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);
        }
        catch (Exception ex) when (IsImageConflict(ex))
        {
            await TryDeleteStoredFileAsync(image.StorageKey);

            return new ImageUploadResult(
                ImageUploadStatus.Conflict);
        }

        return new ImageUploadResult(
            ImageUploadStatus.Success,
            MapToDto(image));
    }

    // List image metadata
    public async Task<IReadOnlyList<AssetImageDto>?> GetAllAsync(
        Guid assetId,
        CancellationToken cancellationToken = default)
    {
        var organizationId = GetOrganizationId();

        var assetExists = await _context.Assets.AnyAsync(
            x => x.Id == assetId &&
                 x.OrganizationId == organizationId,
            cancellationToken);

        if (!assetExists)
            return null;

        return await _context.AssetImages
            .AsNoTracking()
            .Where(x => x.AssetId == assetId &&
                        x.OrganizationId == organizationId)
            .OrderByDescending(x => x.IsPrimary)
            .ThenBy(x => x.DisplayOrder)
            .ThenBy(x => x.CreatedAtUtc)
            .ThenBy(x => x.Id)
            .Select(x => new AssetImageDto(
                x.Id,
                x.AssetId,
                x.ContentType,
                x.FileSize,
                x.IsPrimary,
                x.DisplayOrder))
            .ToListAsync(cancellationToken);
    }

    // Retrieve actual image content
    public async Task<AssetImageFile?> GetFileAsync(
        Guid assetId,
        Guid imageId,
        CancellationToken cancellationToken = default)
    {
        var organizationId = GetOrganizationId();

        var image = await _context.AssetImages
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.Id == imageId &&
                     x.AssetId == assetId &&
                     x.OrganizationId == organizationId,
                cancellationToken);

        if (image == null)
            return null;

        var stream = await _storage.OpenReadAsync(
            image.StorageKey);

        if (stream == null)
            return null;

        return new AssetImageFile(
            stream,
            image.ContentType);
    }

    private static string? DetectContentType(byte[] data)
    {
        byte[] pngSignature =
        {
            0x89, 0x50, 0x4E, 0x47,
            0x0D, 0x0A, 0x1A, 0x0A
        };

        if (data.AsSpan().StartsWith(pngSignature))
            return "image/png";

        if (data.Length >= 3 &&
            data[0] == 0xFF &&
            data[1] == 0xD8 &&
            data[2] == 0xFF)
        {
            return "image/jpeg";
        }

        return null;
    }

    private static AssetImageDto MapToDto(AssetImage image)
    {
        return new AssetImageDto(
            image.Id,
            image.AssetId,
            image.ContentType,
            image.FileSize,
            image.IsPrimary,
            image.DisplayOrder);
    }
    private IQueryable<AssetImage> TenantImages(Guid assetId)
    {
        var organizationId = GetOrganizationId();

        return _context.AssetImages.Where(x =>
            x.AssetId == assetId &&
            x.OrganizationId == organizationId);

    }
    public async Task<ImageMutationStatus> SetPrimaryAsync(
    Guid assetId,
    Guid imageId,
    CancellationToken cancellationToken = default)
    {
        try
        {
            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable,
                    cancellationToken);

            var images = TenantImages(assetId);

            var exists = await images.AnyAsync(
                x => x.Id == imageId,
                cancellationToken);

            if (!exists)
                return ImageMutationStatus.NotFound;

            // Remove previous primary image
            await images
                .Where(x => x.IsPrimary && x.Id != imageId)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(x => x.IsPrimary, false),
                    cancellationToken);

            // Set selected image as primary
            var updated = await images
                .Where(x => x.Id == imageId)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(x => x.IsPrimary, true),
                    cancellationToken);

            if (updated == 0)
                return ImageMutationStatus.NotFound;

            await transaction.CommitAsync(cancellationToken);

            return ImageMutationStatus.Success;
        }
        catch (Exception ex) when (IsImageConflict(ex))
        {
            return ImageMutationStatus.Conflict;
        }
    }
    public async Task<ImageMutationStatus> DeleteAsync(
    Guid assetId,
    Guid imageId,
    CancellationToken cancellationToken = default)
    {
        Guid storageKey;

        try
        {
            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable,
                    cancellationToken);

            var images = TenantImages(assetId);

            var image = await images
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x => x.Id == imageId,
                    cancellationToken);

            if (image == null)
                return ImageMutationStatus.NotFound;

            storageKey = image.StorageKey;

            // Delete database metadata
            var deleted = await images
                .Where(x => x.Id == imageId)
                .ExecuteDeleteAsync(cancellationToken);

            if (deleted == 0)
                return ImageMutationStatus.NotFound;

            // Select another primary image if necessary
            var hasPrimary = await images.AnyAsync(
                x => x.IsPrimary,
                cancellationToken);

            if (!hasPrimary)
            {
                var replacementId = await images
                    .OrderBy(x => x.DisplayOrder)
                    .ThenBy(x => x.CreatedAtUtc)
                    .ThenBy(x => x.Id)
                    .Select(x => (Guid?)x.Id)
                    .FirstOrDefaultAsync(cancellationToken);

                if (replacementId.HasValue)
                {
                    await images
                        .Where(x => x.Id == replacementId.Value)
                        .ExecuteUpdateAsync(
                            setters => setters
                                .SetProperty(x => x.IsPrimary, true),
                            cancellationToken);
                }
            }

            await transaction.CommitAsync(cancellationToken);
        }
        catch (Exception ex) when (IsImageConflict(ex))
        {
            return ImageMutationStatus.Conflict;
        }

        // Delete physical file only after database commit
        await TryDeleteStoredFileAsync(storageKey);

        return ImageMutationStatus.Success;
    }
    private static bool IsImageConflict(Exception ex)
    {
        return ex is SqlException
        { Number: 1205 or 2601 or 2627 or 547 }

            || ex is DbUpdateException
            {
                InnerException: SqlException
                { Number: 1205 or 2601 or 2627 or 547 }
            };
    }

    private async Task TryDeleteStoredFileAsync(Guid storageKey)
    {
        try
        {
            await _storage.DeleteAsync(storageKey);
        }
        catch (Exception ex)
            when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(
                ex,
                "Unable to remove image file {StorageKey}",
                storageKey);
        }
    }

   
}