using System.Security.Claims;
using Calibra.Api.Domain;
using Calibra.Api.Dtos;
using Calibra.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Calibra.Api.Controllers;

/// <summary>Soluționarea contestațiilor de către administrator (SA9, E14).</summary>
[ApiController]
[Route("api/admin/appeals")]
[Authorize(Roles = Roles.Admin)]
[SprintRuleFilter]
public sealed class AppealsController(AppealService appeals) : ControllerBase
{
    private Guid UserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public Task<IReadOnlyList<AppealDto>> List([FromQuery] string? status, CancellationToken ct) =>
        appeals.ListAsync(status, UserId, ct);

    [HttpPost("{appealId:guid}/review")]
    public async Task<IActionResult> Review(Guid appealId, ReviewAppealRequest request, CancellationToken ct)
    {
        await appeals.ReviewAsync(appealId, request, UserId, ct);
        return NoContent();
    }
}
