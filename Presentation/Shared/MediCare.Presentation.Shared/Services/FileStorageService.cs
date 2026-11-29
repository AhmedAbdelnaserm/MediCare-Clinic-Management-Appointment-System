using MediCare.Common.Interface;
using Microsoft.Extensions.Hosting;

namespace MediCare.Presentation.Shared.Services;

/// <summary>
/// Files live under App_Data/records, outside wwwroot, and are only reachable
/// through an authorized controller action. Names are random, never the
/// original file name, so a path cannot be guessed.
/// </summary>
public class FileStorageService : IFileStorageService
{
    private const string FolderName = "App_Data";

    private const string RecordsFolder = "records";

    private readonly string _rootPath;

    public FileStorageService(IHostEnvironment environment)
    {
        _rootPath = Path.Combine(environment.ContentRootPath, FolderName, RecordsFolder);

        Directory.CreateDirectory(_rootPath);
    }

    public async Task<string> SaveAsync(Stream content, string fileName, CancellationToken cancellationToken = default)
    {
        var extension = Path.GetExtension(fileName);

        var storageKey = $"{Guid.NewGuid():N}{extension}".ToLowerInvariant();

        var fullPath = Path.Combine(_rootPath, storageKey);

        await using var target = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);

        await content.CopyToAsync(target, cancellationToken);

        return storageKey;
    }

    public Stream OpenRead(string storageKey)
    {
        var fullPath = Resolve(storageKey);

        return new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
    }

    public bool Exists(string storageKey)
    {
        return File.Exists(Resolve(storageKey));
    }

    public void Delete(string storageKey)
    {
        var fullPath = Resolve(storageKey);

        if (File.Exists(fullPath))
            File.Delete(fullPath);
    }

    private string Resolve(string storageKey)
    {
        // Only a plain file name is accepted; anything with a path separator is rejected
        // so a stored value can never escape the records folder.
        if (string.IsNullOrWhiteSpace(storageKey) || storageKey != Path.GetFileName(storageKey))
            throw new InvalidOperationException("Invalid storage key.");

        var fullPath = Path.GetFullPath(Path.Combine(_rootPath, storageKey));

        if (!fullPath.StartsWith(_rootPath, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Invalid storage key.");

        return fullPath;
    }
}
