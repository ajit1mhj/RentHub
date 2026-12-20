using System;
using System.Collections.Generic;
using System.Text;

namespace RentHub.Application.DTOs.Assets;

public record AssetImageDto(
    Guid Id,
    Guid AssetId,
    string ContentType,
    long FileSize,
    bool IsPrimary,
    int DisplayOrder
);

public record AssetImageFile(
    Stream Content,
    string ContentType
);

public enum ImageUploadStatus
{
    Success,
    AssetNotFound,
    InvalidImage,
    Conflict
}

public record ImageUploadResult(
    ImageUploadStatus Status,
    AssetImageDto? Image = null
);
public enum ImageMutationStatus
{
    Success,
    NotFound,
    Conflict
}