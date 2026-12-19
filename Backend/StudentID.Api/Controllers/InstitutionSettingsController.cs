using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentID.Core.Constants;
using StudentID.Core.DTOs;
using StudentID.Core.Interfaces;

namespace StudentID.Api.Controllers;

[ApiController]
[Route("api/institution-settings")]
[Authorize(Policy = Policies.AdminOnly)]
public sealed class InstitutionSettingsController(
    IInstitutionSettingsService settingsService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<InstitutionSettingsDto>> Get(CancellationToken cancellationToken)
    {
        var settings = await settingsService.GetAsync(cancellationToken);
        return settings is null ? NotFound() : Ok(settings);
    }
}
