using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentID.Core.Constants;
using StudentID.Core.DTOs;
using StudentID.Core.Interfaces;

namespace StudentID.Api.Controllers;

[ApiController]
[Route("api/users")]
[Authorize(Policy = Policies.AdminOnly)]
public sealed class UsersController(IUserManagementService userService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<UserListItemDto>>> List(CancellationToken cancellationToken = default)
    {
        var users = await userService.ListAsync(cancellationToken);
        return Ok(users);
    }

    [HttpPost]
    public async Task<ActionResult<UserListItemDto>> Create(
        [FromBody] CreateUserRequest request,
        CancellationToken cancellationToken = default)
    {
        var actorUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(actorUserId))
        {
            return Unauthorized();
        }

        var result = await userService.CreateAsync(request, actorUserId, cancellationToken);
        return ToActionResult(result, created: true);
    }

    [HttpPut("{id}/role")]
    public async Task<ActionResult<UserListItemDto>> UpdateRole(
        string id,
        [FromBody] UpdateUserRoleRequest request,
        CancellationToken cancellationToken = default)
    {
        var actorUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(actorUserId))
        {
            return Unauthorized();
        }

        var result = await userService.UpdateRoleAsync(id, request, actorUserId, cancellationToken);
        return ToActionResult(result, created: false);
    }

    [HttpPut("{id}/status")]
    public async Task<ActionResult<UserListItemDto>> UpdateStatus(
        string id,
        [FromBody] UpdateUserStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        var actorUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(actorUserId))
        {
            return Unauthorized();
        }

        var result = await userService.UpdateStatusAsync(id, request, actorUserId, cancellationToken);
        return ToActionResult(result, created: false);
    }

    private ActionResult<UserListItemDto> ToActionResult(ServiceResult<UserListItemDto> result, bool created)
    {
        if (result.IsSuccess && result.Value is not null)
        {
            return created
                ? Created($"/api/users/{result.Value.Id}", result.Value)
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
