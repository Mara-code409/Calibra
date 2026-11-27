using System.Net;
using System.Net.Http.Json;
using Calibra.Api.Data;
using Calibra.Api.Domain;
using Calibra.Api.Dtos;
using Xunit;

namespace Calibra.Tests;

public class AuthTests : IClassFixture<CalibraFactory>
{
    private readonly CalibraFactory _f;
    public AuthTests(CalibraFactory f) => _f = f;

    [Fact]
    public async Task Login_cu_date_corecte_intoarce_token_si_rol()
    {
        var res = await _f.CreateClient().PostAsJsonAsync("/api/auth/login",
            new LoginRequest("radu@calibra.test", DataSeeder.DemoPassword));

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.False(string.IsNullOrEmpty(body!.Token));
        Assert.Equal(Roles.ScrumMaster, body.User.Role);
        Assert.Contains(body.User.Teams, t => t.Name == "Phoenix");
    }

    [Fact]
    public async Task Parola_gresita_si_email_inexistent_dau_acelasi_mesaj()
    {
        var client = _f.CreateClient();
        var wrongPass = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("ana@calibra.test", "Gresita123"));
        var noUser = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("nimeni@calibra.test", "Gresita123"));

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPass.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, noUser.StatusCode);
        Assert.Equal(await wrongPass.Content.ReadAsStringAsync(), await noUser.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Me_fara_token_intoarce_401()
    {
        var res = await _f.CreateClient().GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Me_cu_token_intoarce_utilizatorul()
    {
        var client = await _f.ClientFor("ana@calibra.test");
        var me = await client.GetFromJsonAsync<UserDto>("/api/auth/me");
        Assert.Equal("ana@calibra.test", me!.Email);
        Assert.Equal(Roles.Member, me.Role);
    }
}
