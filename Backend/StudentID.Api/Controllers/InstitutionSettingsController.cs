using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentID.Core.Constants;
using StudentID.Core.DTOs;
using StudentID.Core.Interfaces;

namespace StudentID.Api.Controllers;

[ApiController]
[Route("api/institution-settings")]
public sealed class InstitutionSettingsController(
    IInstitutionSettingsService settingsService) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<ActionResult<InstitutionSettingsDto>> Get(CancellationToken cancellationToken = default)
    {
        var settings = await settingsService.GetAsync(cancellationToken);
        return settings is null ? NotFound() : Ok(settings);
    }

    [HttpGet("branding")]
    [Authorize]
    public async Task<ActionResult<InstitutionBrandingDto>> GetBranding(CancellationToken cancellationToken = default)
    {
        var branding = await settingsService.GetBrandingAsync(cancellationToken);
        return branding is null ? NotFound() : Ok(branding);
    }

    [HttpPut]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<ActionResult<InstitutionSettingsDto>> Update(
        [FromBody] UpdateInstitutionSettingsRequest request,
        CancellationToken cancellationToken = default)
    {
        var actorUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(actorUserId))
        {
            return Unauthorized();
        }

        var result = await settingsService.UpdateAsync(request, actorUserId, cancellationToken);
        return ToActionResult(result);
    }

    [HttpPost("logo")]
    [Authorize(Policy = Policies.AdminOnly)]
    [RequestSizeLimit(3 * 1024 * 1024)]
    public async Task<ActionResult<InstitutionSettingsDto>> UploadLogo(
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
            return BadRequest(new ApiErrorResponse("Logo file is required."));
        }

        await using var stream = file.OpenReadStream();
        var result = await settingsService.UploadLogoAsync(stream, file.Length, actorUserId, cancellationToken);
        return ToActionResult(result);
    }

    [HttpGet("logo")]
    [Authorize]
    public async Task<IActionResult> GetLogo(CancellationToken cancellationToken = default)
    {
        var logo = await settingsService.GetLogoAsync(cancellationToken);
        if (logo is null)
        {
            return NotFound(new ApiErrorResponse("Institution logo not found."));
        }

        Response.Headers.CacheControl = "private, no-store";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(logo.Stream, logo.ContentType);
    }

    private ActionResult<InstitutionSettingsDto> ToActionResult(ServiceResult<InstitutionSettingsDto> result)
    {
        if (result.IsSuccess && result.Value is not null)
        {
            return Ok(result.Value);
        }

        return result.ErrorKind switch
        {
            ServiceErrorKind.NotFound => NotFound(new ApiErrorResponse(result.ErrorMessage ?? "Not found.")),
            ServiceErrorKind.Conflict => Conflict(new ApiErrorResponse(result.ErrorMessage ?? "Conflict.")),
            _ => BadRequest(new ApiErrorResponse(result.ErrorMessage ?? "Validation failed."))
        };
    }
}
