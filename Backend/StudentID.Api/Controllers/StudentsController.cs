using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentID.Core.Constants;
using StudentID.Core.DTOs;
using StudentID.Core.Interfaces;

namespace StudentID.Api.Controllers;

[ApiController]
[Route("api/students")]
[Authorize(Policy = Policies.StudentManagement)]
public sealed class StudentsController(IStudentService studentService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResponse<StudentListItemDto>>> List(
        [FromQuery] string? search,
        [FromQuery] Guid? programId,
        [FromQuery] string? credentialStatus,
        [FromQuery] bool? isActive,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var query = new StudentQueryParameters(search, programId, credentialStatus, isActive, page, pageSize);
        var result = await studentService.ListAsync(query, cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<StudentDetailDto>> GetById(Guid id, CancellationToken cancellationToken = default)
    {
        var student = await studentService.GetByIdAsync(id, cancellationToken);
        return student is null
            ? NotFound(new ApiErrorResponse("Student not found."))
            : Ok(student);
    }

    [HttpPost]
    public async Task<ActionResult<StudentDetailDto>> Create(
        [FromBody] CreateStudentRequest request,
        CancellationToken cancellationToken = default)
    {
        var actorUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(actorUserId))
        {
            return Unauthorized();
        }

        var result = await studentService.CreateAsync(request, actorUserId, cancellationToken);
        return ToActionResult(result, created: true);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<StudentDetailDto>> Update(
        Guid id,
        [FromBody] UpdateStudentRequest request,
        CancellationToken cancellationToken = default)
    {
        var actorUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(actorUserId))
        {
            return Unauthorized();
        }

        var result = await studentService.UpdateAsync(id, request, actorUserId, cancellationToken);
        return ToActionResult(result, created: false);
    }

    [HttpPost("{id:guid}/deactivate")]
    public async Task<ActionResult<StudentDetailDto>> Deactivate(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var actorUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(actorUserId))
        {
            return Unauthorized();
        }

        var result = await studentService.DeactivateAsync(id, actorUserId, cancellationToken);
        return ToActionResult(result, created: false);
    }

    [HttpPost("{id:guid}/photo")]
    [RequestSizeLimit(3 * 1024 * 1024)]
    public async Task<ActionResult<StudentDetailDto>> UploadPhoto(
        Guid id,
        IFormFile? file,
        CancellationToken cancellationToken = default)
    {
        var actorUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(actorUserId))
        {
            return Unauthorized();
        }

        if (file is null)
        {
            return BadRequest(new ApiErrorResponse("Photo file is required."));
        }

        await using var stream = file.OpenReadStream();
        var result = await studentService.UploadPhotoAsync(id, stream, file.Length, actorUserId, cancellationToken);
        return ToActionResult(result, created: false);
    }

    [HttpGet("{id:guid}/photo")]
    public async Task<IActionResult> GetPhoto(Guid id, CancellationToken cancellationToken = default)
    {
        var photo = await studentService.GetPhotoAsync(id, cancellationToken);
        if (photo is null)
        {
            return NotFound(new ApiErrorResponse("Student photo not found."));
        }

        Response.Headers.CacheControl = "private, no-store";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(photo.Stream, photo.ContentType);
    }

    private ActionResult<StudentDetailDto> ToActionResult(ServiceResult<StudentDetailDto> result, bool created)
    {
        if (result.IsSuccess && result.Value is not null)
        {
            return created
                ? CreatedAtAction(nameof(GetById), new { id = result.Value.Id }, result.Value)
                : Ok(result.Value);
        }

        return result.ErrorKind switch
        {
            ServiceErrorKind.NotFound => NotFound(new ApiErrorResponse(result.ErrorMessage ?? "Not found.")),
            ServiceErrorKind.Conflict => Conflict(new ApiErrorResponse(result.ErrorMessage ?? "Conflict.")),
            _ => BadRequest(new ApiErrorResponse(result.ErrorMessage ?? "Validation failed."))
        };
    }
}
