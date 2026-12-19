using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentID.Core.Constants;
using StudentID.Core.DTOs;
using StudentID.Core.Interfaces;

namespace StudentID.Api.Controllers;

[ApiController]
[Route("api/verify")]
[Authorize(Policy = Policies.CredentialVerification)]
public sealed class VerificationController(IVerificationService verificationService) : ControllerBase
{
    [HttpGet("{verificationToken}")]
    public async Task<ActionResult<VerificationResponse>> VerifyByToken(
        string verificationToken,
        CancellationToken cancellationToken = default)
    {
        var actorUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(actorUserId))
        {
            return Unauthorized();
        }

        var result = await verificationService.VerifyByTokenAsync(verificationToken, actorUserId, cancellationToken);
        return ToActionResult(result);
    }

    [HttpGet("by-number/{credentialNumber}")]
    public async Task<ActionResult<VerificationResponse>> VerifyByNumber(
        string credentialNumber,
        CancellationToken cancellationToken = default)
    {
        var actorUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(actorUserId))
        {
            return Unauthorized();
        }

        var result = await verificationService.VerifyByCredentialNumberAsync(
            credentialNumber,
            actorUserId,
            cancellationToken);
        return ToActionResult(result);
    }

    [HttpGet("credentials/{credentialNumber}/photo")]
    public async Task<IActionResult> GetCredentialPhoto(
        string credentialNumber,
        CancellationToken cancellationToken = default)
    {
        var photo = await verificationService.GetCredentialPhotoAsync(credentialNumber, cancellationToken);
        if (photo is null)
        {
            return NotFound(new ApiErrorResponse("Photo not found."));
        }

        Response.Headers.CacheControl = "private, no-store";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(photo.Stream, photo.ContentType);
    }

    private ActionResult<VerificationResponse> ToActionResult(VerificationResult result)
    {
        Response.Headers.CacheControl = "no-store";

        return result.CallStatus switch
        {
            VerificationCallStatus.Ok => Ok(result.Response),
            VerificationCallStatus.MalformedInput => BadRequest(new ApiErrorResponse(result.ErrorMessage ?? "Malformed input.")),
            VerificationCallStatus.RateLimited => BuildRateLimitedResult(result.ErrorMessage, result.RetryAfterSeconds),
            _ => BadRequest(new ApiErrorResponse("Verification failed."))
        };
    }

    private ObjectResult BuildRateLimitedResult(string? message, int? retryAfterSeconds)
    {
        if (retryAfterSeconds.HasValue)
        {
            Response.Headers.RetryAfter = retryAfterSeconds.Value.ToString();
        }

        return StatusCode(
            StatusCodes.Status429TooManyRequests,
            new ApiErrorResponse(message ?? "Too many verification requests."));
    }
}
