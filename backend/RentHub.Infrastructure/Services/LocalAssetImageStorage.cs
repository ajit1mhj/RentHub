using System;
using System.Collections.Generic;
using System.Text;
using RentHub.Application.Interfaces;

namespace RentHub.Infrastructure.Services;

public class LocalAssetImageStorage : IAssetImageStorage
{
    private readonly string _storagePath;

    public LocalAssetImageStorage()
    {
        var localAppData = Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData);

        if (string.IsNullOrWhiteSpace(localAppData))
        {
            throw new InvalidOperationException(
                "Local storage directory is unavailable.");
        }

        _storagePath = Path.Combine(
            localAppData,
            "RentHub",
            "AssetImages");

        Directory.CreateDirectory(_storagePath);
    }

    private string GetFilePath(Guid storageKey)
    {
        return Path.Combine(
            _storagePath,
            storageKey.ToString("N"));
    }

    public async Task SaveAsync(
        Guid storageKey,
        byte[] content,
        CancellationToken cancellationToken = default)
    {
        var path = GetFilePath(storageKey);

        // CreateNew prevents accidentally overwriting a file
        await using var stream = new FileStream(
            path,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None);

        await stream.WriteAsync(content, cancellationToken);
    }

    public Task<Stream?> OpenReadAsync(Guid storageKey)
    {
        try
        {
            Stream stream = File.OpenRead(
                GetFilePath(storageKey));

            return Task.FromResult<Stream?>(stream);
        }
        catch (FileNotFoundException)
        {
            return Task.FromResult<Stream?>(null);
        }
        catch (DirectoryNotFoundException)
        {
            return Task.FromResult<Stream?>(null);
        }
    }

    public Task DeleteAsync(Guid storageKey)
    {
        File.Delete(GetFilePath(storageKey));

        return Task.CompletedTask;
    }
}