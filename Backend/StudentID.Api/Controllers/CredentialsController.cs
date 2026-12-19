using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using StudentID.Core.Constants;
using StudentID.Core.DTOs;
using StudentID.Core.Interfaces;

namespace StudentID.Api.Controllers;

[ApiController]
[Route("api/credentials")]
[Authorize(Policy = Policies.StudentManagement)]
public sealed class CredentialsController(
    ICredentialService credentialService,
    ICredentialCardService cardService,
    IQrCodeService qrCodeService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResponse<CredentialDto>>> List(
        [FromQuery] string? search,
        [FromQuery] string? effectiveStatus,
        [FromQuery] bool currentOnly = false,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var query = new CredentialQueryParameters(search, effectiveStatus, currentOnly, page, pageSize);
        var result = await credentialService.ListAsync(query, cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<CredentialDto>> GetById(Guid id, CancellationToken cancellationToken = default)
    {
        var credential = await credentialService.GetByIdAsync(id, cancellationToken);
        return credential is null
            ? NotFound(new ApiErrorResponse("Credential not found."))
            : Ok(credential);
    }

    [HttpGet("/api/students/{studentId:guid}/credentials")]
    public async Task<ActionResult<IReadOnlyList<CredentialDto>>> ListByStudent(
        Guid studentId,
        CancellationToken cancellationToken = default)
    {
        var list = await credentialService.ListByStudentAsync(studentId, cancellationToken);
        return list is null
            ? NotFound(new ApiErrorResponse("Student not found."))
            : Ok(list);
    }

    [HttpGet("{id:guid}/qr")]
    public async Task<IActionResult> GetQrCode(
        Guid id,
        [FromQuery] string format = "png",
        CancellationToken cancellationToken = default)
    {
        var token = await credentialService.GetVerificationTokenAsync(id, cancellationToken);
        if (string.IsNullOrWhiteSpace(token))
        {
            return NotFound(new ApiErrorResponse("Credential not found."));
        }

        Response.Headers.CacheControl = "private, no-store";
        Response.Headers["X-Content-Type-Options"] = "nosniff";

        if (string.Equals(format, "svg", StringComparison.OrdinalIgnoreCase))
        {
            var svg = qrCodeService.GenerateSvg(token);
            return Content(svg, "image/svg+xml");
        }

        var png = qrCodeService.GeneratePng(token);
        return File(png, "image/png");
    }

    [HttpGet("{id:guid}/card")]
    public async Task<ActionResult<CredentialCardDto>> GetCardPreview(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var card = await cardService.GetCardPreviewAsync(id, cancellationToken);
        return card is null
            ? NotFound(new ApiErrorResponse("Credential not found."))
            : Ok(card);
    }

    [HttpGet("{id:guid}/pdf")]
    public async Task<IActionResult> DownloadPdf(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var pdf = await cardService.GeneratePdfAsync(id, cancellationToken);
        if (pdf is null)
        {
            return NotFound(new ApiErrorResponse("Credential not found."));
        }

        Response.Headers.CacheControl = "private, no-store";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(pdf.Bytes, "application/pdf", pdf.FileName);
    }

    [HttpPost]
    public async Task<ActionResult<CredentialDto>> Issue(
        [FromBody] IssueCredentialRequest request,
        CancellationToken cancellationToken = default)
    {
        var actorUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(actorUserId))
        {
            return Unauthorized();
        }

        var result = await credentialService.IssueAsync(request, actorUserId, cancellationToken);
        return ToActionResult(result, created: true);
    }

    [HttpPost("{id:guid}/renew")]
    public async Task<ActionResult<CredentialDto>> Renew(
        Guid id,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] RenewCredentialRequest? request = null,
        CancellationToken cancellationToken = default)
    {
        var actorUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(actorUserId))
        {
            return Unauthorized();
        }

        var result = await credentialService.RenewAsync(id, request, actorUserId, cancellationToken);
        return ToActionResult(result, created: true);
    }

    [HttpPost("{id:guid}/suspend")]
    public async Task<ActionResult<CredentialDto>> Suspend(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var actorUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(actorUserId))
        {
            return Unauthorized();
        }

        var result = await credentialService.SuspendAsync(id, actorUserId, cancellationToken);
        return ToActionResult(result, created: false);
    }

    [HttpPost("{id:guid}/reactivate")]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<ActionResult<CredentialDto>> Reactivate(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var actorUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(actorUserId))
        {
            return Unauthorized();
        }

        var result = await credentialService.ReactivateAsync(id, actorUserId, cancellationToken);
        return ToActionResult(result, created: false);
    }

    [HttpPost("{id:guid}/revoke")]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<ActionResult<CredentialDto>> Revoke(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var actorUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(actorUserId))
        {
            return Unauthorized();
        }

        var result = await credentialService.RevokeAsync(id, actorUserId, cancellationToken);
        return ToActionResult(result, created: false);
    }

    private ActionResult<CredentialDto> ToActionResult(ServiceResult<CredentialDto> result, bool created)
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
