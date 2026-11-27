using System.Net;
using System.Net.Http.Json;
using Calibra.Api.Data;
using Calibra.Api.Domain;
using Calibra.Api.Dtos;
using Xunit;

namespace Calibra.Tests;

public class AdminTests : IClassFixture<CalibraFactory>
{
    private readonly CalibraFactory _f;
    public AdminTests(CalibraFactory f) => _f = f;

    [Fact]
    public async Task Membrul_nu_are_acces_la_administrare()
    {
        var client = await _f.ClientFor("mihai@calibra.test");
        var res = await client.GetAsync("/api/admin/users");
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    [Fact]
    public async Task Scrum_Masterul_nu_are_acces_la_administrare()
    {
        var client = await _f.ClientFor("radu@calibra.test");
        var res = await client.GetAsync("/api/admin/teams");
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    [Fact]
    public async Task Adminul_vede_lista_de_conturi()
    {
        var client = await _f.ClientFor("admin@calibra.test");
        var users = await client.GetFromJsonAsync<List<UserDto>>("/api/admin/users");
        Assert.True(users!.Count >= 6);
    }

    [Fact]
    public async Task Email_duplicat_intoarce_409()
    {
        var client = await _f.ClientFor("admin@calibra.test");
        var res = await client.PostAsJsonAsync("/api/admin/users",
            new CreateUserRequest("ana@calibra.test", "Altă Ana", "Parola123", Roles.Member, null));
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
    }

    [Fact]
    public async Task Cont_nou_poate_intra_iar_dupa_dezactivare_nu_mai_poate()
    {
        var admin = await _f.ClientFor("admin@calibra.test");
        var create = await admin.PostAsJsonAsync("/api/admin/users",
            new CreateUserRequest("test.dezactivare@calibra.test", "Test Dezactivare", "Parola123", Roles.Member, null));
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var user = await create.Content.ReadFromJsonAsync<UserDto>();

        // contul nou intră și are un token valid
        var userClient = await _f.ClientFor("test.dezactivare@calibra.test", "Parola123");

        var deact = await admin.PostAsync($"/api/admin/users/{user!.Id}/deactivate", null);
        Assert.Equal(HttpStatusCode.OK, deact.StatusCode);

        // nu se mai poate autentifica
        var login = await _f.CreateClient().PostAsJsonAsync("/api/auth/login",
            new LoginRequest("test.dezactivare@calibra.test", "Parola123"));
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);

        // iar tokenul vechi nu mai e acceptat
        var me = await userClient.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
    }

    [Fact]
    public async Task Crearea_unui_cont_apare_in_jurnalul_de_audit()
    {
        var admin = await _f.ClientFor("admin@calibra.test");
        await admin.PostAsJsonAsync("/api/admin/users",
            new CreateUserRequest("audit.test@calibra.test", "Audit Test", "Parola123", Roles.Member, null));

        var audit = await admin.GetFromJsonAsync<List<AuditDto>>("/api/admin/audit");
        Assert.Contains(audit!, a => a.ObjectType == "USER" && a.Action == "CREATE" && a.AfterJson!.Contains("audit.test@calibra.test"));
    }

    [Fact]
    public async Task Echipa_cu_nume_duplicat_intoarce_409()
    {
        var admin = await _f.ClientFor("admin@calibra.test");
        var res = await admin.PostAsJsonAsync("/api/admin/teams", new CreateTeamRequest("Phoenix"));
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
    }

    [Fact]
    public async Task Adminul_nu_isi_poate_dezactiva_propriul_cont()
    {
        var admin = await _f.ClientFor("admin@calibra.test");
        var me = await admin.GetFromJsonAsync<UserDto>("/api/auth/me");
        var res = await admin.PostAsync($"/api/admin/users/{me!.Id}/deactivate", null);
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }
}
