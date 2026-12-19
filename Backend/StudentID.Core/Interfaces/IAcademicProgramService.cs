using StudentID.Core.DTOs;

namespace StudentID.Core.Interfaces;

public interface IAcademicProgramService
{
    Task<IReadOnlyList<AcademicProgramDto>> ListAsync(bool activeOnly, CancellationToken cancellationToken = default);
    Task<ServiceResult<AcademicProgramDto>> CreateAsync(CreateAcademicProgramRequest request, string actorUserId, CancellationToken cancellationToken = default);
    Task<ServiceResult<AcademicProgramDto>> UpdateAsync(Guid id, UpdateAcademicProgramRequest request, string actorUserId, CancellationToken cancellationToken = default);
}
