using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentID.Core.Constants;
using StudentID.Core.DTOs;
using StudentID.Core.Interfaces;

namespace StudentID.Api.Controllers;

[ApiController]
[Route("api/audit")]
[Authorize(Policy = Policies.StudentManagement)]
public sealed class AuditController(IAuditService auditService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResponse<AuditLogItemDto>>> List(
        [FromQuery] string? action,
        [FromQuery] string? entityType,
        [FromQuery] string? actor,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        var isAdmin = User.IsInRole(Roles.Admin);
        var query = new AuditQueryParameters(action, entityType, actor, from, to, page, pageSize);
        var result = await auditService.ListAsync(query, isAdmin, cancellationToken);
        return Ok(result);
    }
}
