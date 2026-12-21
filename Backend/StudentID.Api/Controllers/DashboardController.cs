using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentID.Core.Constants;
using StudentID.Core.DTOs;
using StudentID.Core.Interfaces;

namespace StudentID.Api.Controllers;

[ApiController]
[Route("api/dashboard")]
[Authorize(Policy = Policies.StudentManagement)]
public sealed class DashboardController(IDashboardService dashboardService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<DashboardSummaryDto>> Get(CancellationToken cancellationToken = default)
    {
        var summary = await dashboardService.GetSummaryAsync(cancellationToken);
        return Ok(summary);
    }
}
