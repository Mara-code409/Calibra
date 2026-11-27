using Calibra.Api.Data;
using Calibra.Api.Domain;
using Calibra.Api.Dtos;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Calibra.Api.Services;

public class UserMapper
{
    private readonly AppDbContext _db;
    private readonly UserManager<AppUser> _users;

    public UserMapper(AppDbContext db, UserManager<AppUser> users)
    {
        _db = db;
        _users = users;
    }

    public async Task<string> RoleOf(AppUser u) =>
        (await _users.GetRolesAsync(u)).FirstOrDefault() ?? Roles.Member;

    public async Task<UserDto> ToDto(AppUser u)
    {
        var teams = await _db.Memberships
            .Where(m => m.UserId == u.Id)
            .Select(m => new TeamRefDto(m.TeamId, m.Team!.Name))
            .ToListAsync();
        return new UserDto(u.Id, u.Email ?? "", u.FullName, await RoleOf(u), u.IsActive, teams);
    }
}
