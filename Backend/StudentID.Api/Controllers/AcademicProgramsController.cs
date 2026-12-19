using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentID.Core.Constants;
using StudentID.Core.DTOs;
using StudentID.Core.Interfaces;

namespace StudentID.Api.Controllers;

[ApiController]
[Route("api/programs")]
public sealed class AcademicProgramsController(
    IAcademicProgramService programService) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = Policies.StudentManagement)]
    public async Task<ActionResult<IReadOnlyList<AcademicProgramDto>>> List(
        [FromQuery] bool activeOnly = false,
        CancellationToken cancellationToken = default)
    {
        var programs = await programService.ListAsync(activeOnly, cancellationToken);
        return Ok(programs);
    }

    [HttpPost]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<ActionResult<AcademicProgramDto>> Create(
        [FromBody] CreateAcademicProgramRequest request,
        CancellationToken cancellationToken = default)
    {
        var actorUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(actorUserId))
        {
            return Unauthorized();
        }

        var result = await programService.CreateAsync(request, actorUserId, cancellationToken);
        return ToActionResult(result, created: true);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<ActionResult<AcademicProgramDto>> Update(
        Guid id,
        [FromBody] UpdateAcademicProgramRequest request,
        CancellationToken cancellationToken = default)
    {
        var actorUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(actorUserId))
        {
            return Unauthorized();
        }

        var result = await programService.UpdateAsync(id, request, actorUserId, cancellationToken);
        return ToActionResult(result, created: false);
    }

    private ActionResult<AcademicProgramDto> ToActionResult(ServiceResult<AcademicProgramDto> result, bool created)
    {
        if (result.IsSuccess && result.Value is not null)
        {
            return created
                ? Created($"/api/programs/{result.Value.Id}", result.Value)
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
