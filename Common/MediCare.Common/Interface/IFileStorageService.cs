namespace MediCare.Common.Interface;

/// <summary>
/// Stores uploaded files outside the public web root and hands back a
/// relative key that the application can resolve again for download.
/// </summary>
public interface IFileStorageService
{
    Task<string> SaveAsync(Stream content, string fileName, CancellationToken cancellationToken = default);

    Stream OpenRead(string storageKey);

    bool Exists(string storageKey);

    void Delete(string storageKey);
}
