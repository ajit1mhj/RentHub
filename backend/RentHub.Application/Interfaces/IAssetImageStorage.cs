using System;
using System.Collections.Generic;
using System.Text;

namespace RentHub.Application.Interfaces;

public interface IAssetImageStorage
{
    Task SaveAsync(
        Guid storageKey,
        byte[] content,
        CancellationToken cancellationToken = default);

    Task<Stream?> OpenReadAsync(Guid storageKey);

    Task DeleteAsync(Guid storageKey);
}