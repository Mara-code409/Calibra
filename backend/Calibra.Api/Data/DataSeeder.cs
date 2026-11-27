using Calibra.Api.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Calibra.Api.Data;

/// <summary>
/// Date demonstrative pentru Sprintul 1: rolurile, un administrator, un Scrum Master,
/// patru membri, echipa Phoenix și insignele. Rulează doar dacă baza nu are utilizatori.
/// </summary>
public static class DataSeeder
{
    public const string DemoPassword = "Calibra2026!";

    public static async Task SeedAsync(IServiceProvider sp, bool demoData)
    {
        var db = sp.GetRequiredService<AppDbContext>();
        var roles = sp.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        var users = sp.GetRequiredService<UserManager<AppUser>>();

        foreach (var r in Roles.All)
            if (!await roles.RoleExistsAsync(r))
                await roles.CreateAsync(new IdentityRole<Guid>(r));

        if (!await db.Badges.AnyAsync())
        {
            db.Badges.AddRange(
                new Badge { Code = "FIRST_SPRINT", Name = "Primul sprint", Rule = "a estimat toate întrebările primului sprint" },
                new Badge { Code = "CONSISTENT", Name = "Constant", Rule = "trei sprinturi consecutive cu media Brier sub 0,20" });
            await db.SaveChangesAsync();
        }

        if (!demoData || await users.Users.AnyAsync()) return;

        var team = new Team { Name = "Phoenix" };
        db.Teams.Add(team);
        await db.SaveChangesAsync();

        var people = new (string Email, string Name, string Role, bool InTeam)[]
        {
            ("admin@calibra.test", "Administrator", Roles.Admin, false),
            ("radu@calibra.test", "Radu Ene", Roles.ScrumMaster, true),
            ("ana@calibra.test", "Ana Pop", Roles.Member, true),
            ("mihai@calibra.test", "Mihai Stan", Roles.Member, true),
            ("ioana@calibra.test", "Ioana Marin", Roles.Member, true),
            ("vlad@calibra.test", "Vlad Dobre", Roles.Member, true),
        };

        foreach (var p in people)
        {
            var u = new AppUser { UserName = p.Email, Email = p.Email, FullName = p.Name, EmailConfirmed = true };
            var res = await users.CreateAsync(u, DemoPassword);
            if (!res.Succeeded)
                throw new InvalidOperationException("Seed: " + string.Join("; ", res.Errors.Select(e => e.Description)));
            await users.AddToRoleAsync(u, p.Role);
            if (p.InTeam) db.Memberships.Add(new Membership { UserId = u.Id, TeamId = team.Id });
        }
        await db.SaveChangesAsync();
    }
}
