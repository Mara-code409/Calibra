using System.Security.Claims;
using Calibra.Api.Data;
using Calibra.Api.Domain;
using Calibra.Api.Dtos;
using Calibra.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Calibra.Api.Controllers;

/// <summary>Echipele: administrare (SA2) și echipele utilizatorului curent.</summary>
[ApiController]
[Route("api")]
public class TeamsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly UserManager<AppUser> _users;
    private readonly AuditService _audit;

    public TeamsController(AppDbContext db, UserManager<AppUser> users, AuditService audit)
    {
        _db = db;
        _users = users;
        _audit = audit;
    }

    [HttpGet("teams/mine")]
    [Authorize]
    public async Task<ActionResult<List<TeamRefDto>>> Mine()
    {
        var id = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        return await _db.Memberships.Where(m => m.UserId == id)
            .Select(m => new TeamRefDto(m.TeamId, m.Team!.Name))
            .ToListAsync();
    }

    [HttpGet("admin/teams")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<List<TeamDto>>> List()
    {
        var teams = await _db.Teams
            .Include(t => t.Memberships).ThenInclude(m => m.User)
            .OrderBy(t => t.Name)
            .ToListAsync();
        var result = new List<TeamDto>();
        foreach (var t in teams)
        {
            var members = new List<TeamMemberDto>();
            foreach (var m in t.Memberships.OrderBy(m => m.User!.FullName))
            {
                var role = (await _users.GetRolesAsync(m.User!)).FirstOrDefault() ?? Roles.Member;
                members.Add(new TeamMemberDto(m.UserId, m.User!.FullName, m.User.Email ?? "", role));
            }
            result.Add(new TeamDto(t.Id, t.Name, members));
        }
        return result;
    }

    [HttpPost("admin/teams")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<TeamDto>> Create(CreateTeamRequest req)
    {
        var name = req.Name.Trim();
        if (await _db.Teams.AnyAsync(t => t.Name == name))
            return Conflict(new ProblemDetails { Title = "Există deja o echipă cu acest nume.", Status = 409 });
        var team = new Team { Name = name };
        _db.Teams.Add(team);
        _audit.Add("TEAM", team.Id.ToString(), "CREATE", after: new { team.Name });
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(List), null, new TeamDto(team.Id, team.Name, new List<TeamMemberDto>()));
    }

    [HttpPost("admin/teams/{teamId:guid}/members")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> AddMember(Guid teamId, AddMemberRequest req)
    {
        if (!await _db.Teams.AnyAsync(t => t.Id == teamId)) return NotFound();
        var user = await _users.FindByIdAsync(req.UserId.ToString());
        if (user is null) return NotFound();
        if ((await _users.GetRolesAsync(user)).Contains(Roles.Admin))
            return BadRequest(new ProblemDetails { Title = "Administratorii nu fac parte din echipe.", Status = 400 });
        if (await _db.Memberships.AnyAsync(m => m.TeamId == teamId && m.UserId == req.UserId))
            return Conflict(new ProblemDetails { Title = "Utilizatorul face deja parte din echipă.", Status = 409 });

        _db.Memberships.Add(new Membership { TeamId = teamId, UserId = req.UserId });
        _audit.Add("MEMBERSHIP", $"{teamId}:{req.UserId}", "ADD");
        await _db.SaveChangesAsync();
        return NoContent();
    }

    [HttpDelete("admin/teams/{teamId:guid}/members/{userId:guid}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> RemoveMember(Guid teamId, Guid userId)
    {
        var m = await _db.Memberships.FindAsync(userId, teamId);
        if (m is null) return NotFound();
        _db.Memberships.Remove(m);
        _audit.Add("MEMBERSHIP", $"{teamId}:{userId}", "REMOVE");
        await _db.SaveChangesAsync();
        return NoContent();
    }

    [HttpGet("admin/audit")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<List<AuditDto>>> Audit([FromQuery] int take = 50)
    {
        take = Math.Clamp(take, 1, 200);
        return await _db.AuditEvents.OrderByDescending(a => a.Id).Take(take)
            .Select(a => new AuditDto(a.Id, a.ActorId, a.ObjectType, a.ObjectId, a.Action, a.BeforeJson, a.AfterJson, a.OccurredAt))
            .ToListAsync();
    }
}
