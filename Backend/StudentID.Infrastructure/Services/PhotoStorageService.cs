using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using StudentID.Core.DTOs;
using StudentID.Core.Interfaces;

namespace StudentID.Infrastructure.Services;

public sealed class PhotoStorageService : IPhotoStorageService
{
    public const long MaxPhotoBytes = 2 * 1024 * 1024;
    private readonly string _photosRoot;

    public PhotoStorageService(IConfiguration configuration, IHostEnvironment environment)
    {
        var configuredPath = configuration["Storage:PhotosPath"];
        if (string.IsNullOrWhiteSpace(configuredPath))
        {
            configuredPath = Path.Combine("App_Data", "photos");
        }

        _photosRoot = Path.IsPathRooted(configuredPath)
            ? Path.GetFullPath(configuredPath)
            : Path.GetFullPath(Path.Combine(environment.ContentRootPath, configuredPath));
    }

    public async Task<ServiceResult<string>> SaveAsync(
        Stream content,
        long contentLength,
        CancellationToken cancellationToken = default)
    {
        if (contentLength <= 0)
        {
            return ServiceResult<string>.Validation("Photo file is empty.");
        }

        if (contentLength > MaxPhotoBytes)
        {
            return ServiceResult<string>.Validation("Photo file exceeds the 2 MB maximum size.");
        }

        using var buffer = new MemoryStream((int)Math.Min(contentLength, MaxPhotoBytes));
        var readChunk = new byte[16 * 1024];
        long totalRead = 0;

        while (true)
        {
            var bytesRead = await content.ReadAsync(readChunk, cancellationToken);
            if (bytesRead == 0)
            {
                break;
            }

            totalRead += bytesRead;
            if (totalRead > MaxPhotoBytes)
            {
                return ServiceResult<string>.Validation("Photo file exceeds the 2 MB maximum size.");
            }

            buffer.Write(readChunk, 0, bytesRead);
        }

        if (totalRead == 0)
        {
            return ServiceResult<string>.Validation("Photo file is empty.");
        }

        var bytes = buffer.GetBuffer();
        var extension = DetectAllowedImageExtension(bytes.AsSpan(0, (int)totalRead));
        if (extension is null)
        {
            return ServiceResult<string>.Validation("Unsupported image format. Only JPEG, PNG, and WebP are allowed.");
        }

        Directory.CreateDirectory(_photosRoot);
        var storedFileName = $"{Guid.NewGuid():N}{extension}";
        var destinationPath = ResolveSafePath(storedFileName);
        if (destinationPath is null)
        {
            return ServiceResult<string>.Validation("Invalid storage path.");
        }

        await using var fileStream = new FileStream(
            destinationPath,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 81920,
            useAsync: true);

        await fileStream.WriteAsync(bytes.AsMemory(0, (int)totalRead), cancellationToken);
        return ServiceResult<string>.Ok(storedFileName);
    }

    public PhotoFileResult? OpenRead(string storedFileName)
    {
        var fullPath = ResolveSafePath(storedFileName);
        if (fullPath is null || !File.Exists(fullPath))
        {
            return null;
        }

        var contentType = Path.GetExtension(fullPath).ToLowerInvariant() switch
        {
            ".jpg" => "image/jpeg",
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => null
        };

        if (contentType is null)
        {
            return null;
        }

        var stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        return new PhotoFileResult(stream, contentType);
    }

    public void DeleteIfExists(string? storedFileName)
    {
        if (string.IsNullOrWhiteSpace(storedFileName))
        {
            return;
        }

        var fullPath = ResolveSafePath(storedFileName);
        if (fullPath is not null && File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }
    }

    private string? ResolveSafePath(string storedFileName)
    {
        if (string.IsNullOrWhiteSpace(storedFileName)
            || Path.GetFileName(storedFileName) != storedFileName)
        {
            return null;
        }

        var fullPath = Path.GetFullPath(Path.Combine(_photosRoot, storedFileName));
        var rootWithSep = _photosRoot.EndsWith(Path.DirectorySeparatorChar)
            ? _photosRoot
            : _photosRoot + Path.DirectorySeparatorChar;

        return fullPath.StartsWith(rootWithSep, StringComparison.OrdinalIgnoreCase)
            ? fullPath
            : null;
    }

    private static string? DetectAllowedImageExtension(ReadOnlySpan<byte> data)
    {
        // JPEG: FF D8 FF
        if (data.Length >= 3 && data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF)
        {
            return ".jpg";
        }

        // PNG: 89 50 4E 47 0D 0A 1A 0A
        if (data.Length >= 8
            && data[0] == 0x89 && data[1] == 0x50 && data[2] == 0x4E && data[3] == 0x47
            && data[4] == 0x0D && data[5] == 0x0A && data[6] == 0x1A && data[7] == 0x0A)
        {
            return ".png";
        }

        // WebP: RIFF....WEBP
        if (data.Length >= 12
            && data[0] == 0x52 && data[1] == 0x49 && data[2] == 0x46 && data[3] == 0x46
            && data[8] == 0x57 && data[9] == 0x45 && data[10] == 0x42 && data[11] == 0x50)
        {
            return ".webp";
        }

        return null;
    }
}
