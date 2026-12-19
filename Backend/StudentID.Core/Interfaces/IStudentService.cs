using StudentID.Core.DTOs;

namespace StudentID.Core.Interfaces;

public interface IStudentService
{
    Task<PagedResponse<StudentListItemDto>> ListAsync(StudentQueryParameters query, CancellationToken cancellationToken = default);
    Task<StudentDetailDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ServiceResult<StudentDetailDto>> CreateAsync(CreateStudentRequest request, string actorUserId, CancellationToken cancellationToken = default);
    Task<ServiceResult<StudentDetailDto>> UpdateAsync(Guid id, UpdateStudentRequest request, string actorUserId, CancellationToken cancellationToken = default);
    Task<ServiceResult<StudentDetailDto>> DeactivateAsync(Guid id, string actorUserId, CancellationToken cancellationToken = default);
    Task<ServiceResult<StudentDetailDto>> UploadPhotoAsync(Guid id, Stream content, long contentLength, string actorUserId, CancellationToken cancellationToken = default);
    Task<PhotoFileResult?> GetPhotoAsync(Guid id, CancellationToken cancellationToken = default);
}
