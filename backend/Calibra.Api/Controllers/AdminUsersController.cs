using Calibra.Api.Data;
using Calibra.Api.Domain;
using Calibra.Api.Dtos;
using Calibra.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Calibra.Api.Controllers;

/// <summary>Gestionarea conturilor de către administrator (SA2, E13).</summary>
[ApiController]
[Route("api/admin/users")]
[Authorize(Roles = Roles.Admin)]
public class AdminUsersController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly UserManager<AppUser> _users;
    private readonly UserMapper _mapper;
    private readonly AuditService _audit;

    public AdminUsersController(AppDbContext db, UserManager<AppUser> users, UserMapper mapper, AuditService audit)
    {
        _db = db;
        _users = users;
        _mapper = mapper;
        _audit = audit;
    }

    [HttpGet]
    public async Task<ActionResult<List<UserDto>>> List()
    {
        var all = await _users.Users.OrderBy(u => u.FullName).ToListAsync();
        var result = new List<UserDto>();
        foreach (var u in all) result.Add(await _mapper.ToDto(u));
        return result;
    }

    [HttpPost]
    public async Task<ActionResult<UserDto>> Create(CreateUserRequest req)
    {
        if (!Roles.All.Contains(req.Role))
            return BadRequest(new ProblemDetails { Title = "Rol necunoscut.", Status = 400 });
        if (await _users.FindByEmailAsync(req.Email) is not null)
            return Conflict(new ProblemDetails { Title = "Există deja un cont cu acest email.", Status = 409 });
        if (req.TeamId is Guid tid && !await _db.Teams.AnyAsync(t => t.Id == tid))
            return BadRequest(new ProblemDetails { Title = "Echipa nu există.", Status = 400 });

        var user = new AppUser { UserName = req.Email, Email = req.Email, FullName = req.FullName.Trim(), EmailConfirmed = true };
        var created = await _users.CreateAsync(user, req.Password);
        if (!created.Succeeded)
            return BadRequest(new ProblemDetails { Title = string.Join(" ", created.Errors.Select(e => e.Description)), Status = 400 });
        await _users.AddToRoleAsync(user, req.Role);

        if (req.TeamId is Guid teamId && req.Role != Roles.Admin)
            _db.Memberships.Add(new Membership { UserId = user.Id, TeamId = teamId });

        _audit.Add("USER", user.Id.ToString(), "CREATE", after: new { user.Email, user.FullName, req.Role, req.TeamId });
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(List), null, await _mapper.ToDto(user));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<UserDto>> Update(Guid id, UpdateUserRequest req)
    {
        if (!Roles.All.Contains(req.Role))
            return BadRequest(new ProblemDetails { Title = "Rol necunoscut.", Status = 400 });
        var user = await _users.FindByIdAsync(id.ToString());
        if (user is null) return NotFound();

        var oldRole = await _mapper.RoleOf(user);
        var before = new { user.FullName, Role = oldRole };
        if (oldRole == Roles.Admin && req.Role != Roles.Admin && await IsLastActiveAdmin(user))
            return BadRequest(new ProblemDetails { Title = "Nu poți schimba rolul ultimului administrator activ.", Status = 400 });

        user.FullName = req.FullName.Trim();
        await _users.UpdateAsync(user);
        if (oldRole != req.Role)
        {
            await _users.RemoveFromRoleAsync(user, oldRole);
            await _users.AddToRoleAsync(user, req.Role);
        }

        _audit.Add("USER", user.Id.ToString(), "UPDATE", before, new { user.FullName, req.Role });
        await _db.SaveChangesAsync();
        return await _mapper.ToDto(user);
    }

    [HttpPost("{id:guid}/deactivate")]
    public async Task<ActionResult<UserDto>> Deactivate(Guid id) => await SetActive(id, false);

    [HttpPost("{id:guid}/activate")]
    public async Task<ActionResult<UserDto>> Activate(Guid id) => await SetActive(id, true);

    private async Task<ActionResult<UserDto>> SetActive(Guid id, bool active)
    {
        var user = await _users.FindByIdAsync(id.ToString());
        if (user is null) return NotFound();
        if (!active && user.Id == _audit.CurrentUserId())
            return BadRequest(new ProblemDetails { Title = "Nu îți poți dezactiva propriul cont.", Status = 400 });
        if (!active && await _mapper.RoleOf(user) == Roles.Admin && await IsLastActiveAdmin(user))
            return BadRequest(new ProblemDetails { Title = "Nu poți dezactiva ultimul administrator activ.", Status = 400 });

        if (user.IsActive != active)
        {
            user.IsActive = active;
            await _users.UpdateAsync(user);
            _audit.Add("USER", user.Id.ToString(), active ? "ACTIVATE" : "DEACTIVATE");
            await _db.SaveChangesAsync();
        }
        return await _mapper.ToDto(user);
    }

    private async Task<bool> IsLastActiveAdmin(AppUser user)
    {
        var admins = await _users.GetUsersInRoleAsync(Roles.Admin);
        return admins.Count(a => a.IsActive && a.Id != user.Id) == 0;
    }
}
