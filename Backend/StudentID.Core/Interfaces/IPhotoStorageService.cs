using StudentID.Core.DTOs;

namespace StudentID.Core.Interfaces;

public interface IPhotoStorageService
{
    Task<ServiceResult<string>> SaveAsync(Stream content, long contentLength, CancellationToken cancellationToken = default);
    PhotoFileResult? OpenRead(string storedFileName);
    void DeleteIfExists(string? storedFileName);
}
