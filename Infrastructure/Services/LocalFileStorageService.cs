#nullable enable
using Microsoft.Extensions.Logging;
using SaaSForge.Application.Common.Interfaces;

namespace SaaSForge.Infrastructure.Services;

public class LocalFileStorageService : IFileStorageService
{
    private readonly ILogger<LocalFileStorageService> _logger;
    private const string UploadsRoot = "uploads";

    public LocalFileStorageService(ILogger<LocalFileStorageService> logger)
    {
        _logger = logger;
    }

    public async Task<string> SaveAsync(Stream fileStream, string fileName, string contentType, string folder, CancellationToken ct = default)
    {
        var sanitizedFolder = Path.GetFileName(folder);
        var extension = Path.GetExtension(fileName);
        var safeFileName = $"{Guid.NewGuid()}{extension}";
        var relativePath = Path.Combine(UploadsRoot, sanitizedFolder, safeFileName);
        var fullPath = Path.Combine(Directory.GetCurrentDirectory(), relativePath);

        var dir = Path.GetDirectoryName(fullPath)!;
        Directory.CreateDirectory(dir);

        await using var fs = new FileStream(fullPath, FileMode.Create, FileAccess.Write);
        await fileStream.CopyToAsync(fs, ct);

        _logger.LogInformation("File saved: {Path} ({ContentType})", relativePath, contentType);
        return relativePath.Replace('\\', '/');
    }

    public Task DeleteAsync(string relativePath, CancellationToken ct = default)
    {
        var fullPath = Path.Combine(Directory.GetCurrentDirectory(), relativePath);

        // Ensure path is under uploads root
        var uploadsFullPath = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), UploadsRoot));
        var resolvedPath = Path.GetFullPath(fullPath);
        if (!resolvedPath.StartsWith(uploadsFullPath, StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogWarning("Attempted to delete file outside uploads root: {Path}", relativePath);
            return Task.CompletedTask;
        }

        if (File.Exists(resolvedPath))
        {
            File.Delete(resolvedPath);
            _logger.LogInformation("File deleted: {Path}", relativePath);
        }

        return Task.CompletedTask;
    }
}
