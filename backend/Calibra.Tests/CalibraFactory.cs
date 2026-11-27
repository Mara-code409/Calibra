using System.Net.Http.Headers;
using System.Net.Http.Json;
using Calibra.Api.Data;
using Calibra.Api.Dtos;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Calibra.Tests;

/// <summary>Pornește API-ul în memorie, cu bază InMemory nouă și datele demo.</summary>
public class CalibraFactory : WebApplicationFactory<Program>
{
    private readonly string _dbName = "tests-" + Guid.NewGuid();

    static CalibraFactory()
    {
        // Program.cs citește cheia JWT înainte de build; variabila de mediu e varianta sigură.
        Environment.SetEnvironmentVariable("Jwt__Key", "cheie-pentru-teste-cel-putin-32-caractere!!");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("TestDbName", _dbName);
        builder.UseSetting("Jwt:Key", "cheie-pentru-teste-cel-putin-32-caractere!!");
        builder.UseSetting("Seed:DemoData", "true");
    }

    public async Task<HttpClient> ClientFor(string email, string password = DataSeeder.DemoPassword)
    {
        var client = CreateClient();
        var res = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password));
        res.EnsureSuccessStatusCode();
        var body = await res.Content.ReadFromJsonAsync<LoginResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body!.Token);
        return client;
    }
}
