using System.Net.Http.Json;
using Calibra.Api.Dtos;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Calibra.Tests;

/// <summary>Ceas controlat de test: sprintul „trece” prin faze fără să așteptăm timp real.</summary>
public sealed class MutableClock : TimeProvider
{
    public DateTimeOffset Now { get; set; } = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);
    public override DateTimeOffset GetUtcNow() => Now;
}

public sealed class ClockedFactory : CalibraFactory
{
    public MutableClock Clock { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
        });
    }
}

/// <summary>Pașii comuni ai scenariilor de sprint 3: creare, publicare, estimare, încheiere.</summary>
internal static class Flow
{
    public static async Task<(Guid TeamId, Guid UserId)> Me(HttpClient client)
    {
        var user = (await client.GetFromJsonAsync<UserDto>("/api/auth/me"))!;
        return (user.Teams.Count > 0 ? user.Teams[0].Id : Guid.Empty, user.Id);
    }

    public static async Task<SprintDto> CreateSprint(HttpClient master, ClockedFactory factory, Guid teamId)
    {
        var request = new CreateSprintRequest(teamId, "Sprint de test", factory.Clock.Now.AddHours(1), factory.Clock.Now.AddDays(1));
        var result = await master.PostAsJsonAsync("/api/sprints", request);
        Assert.Equal(System.Net.HttpStatusCode.Created, result.StatusCode);
        return (await result.Content.ReadFromJsonAsync<SprintDto>())!;
    }

    public static async Task<Guid> AddQuestion(HttpClient master, SprintDto sprint, Guid assigneeId, string title = "Login API")
    {
        var result = await master.PostAsJsonAsync($"/api/sprints/{sprint.Id}/questions",
            new QuestionRequest(title, "Backend", assigneeId, "Autentificarea respectă criteriile de acceptare."));
        Assert.Equal(System.Net.HttpStatusCode.Created, result.StatusCode);
        return (await result.Content.ReadFromJsonAsync<Reference>())!.Id;
    }

    public static async Task Publish(HttpClient master, SprintDto sprint) =>
        (await master.PostAsync($"/api/sprints/{sprint.Id}/publish", null)).EnsureSuccessStatusCode();

    public static async Task Estimate(HttpClient member, SprintDto sprint, Guid questionId, int probability) =>
        (await member.PutAsJsonAsync($"/api/sprints/{sprint.Id}/questions/{questionId}/prediction",
            new SavePredictionRequest(probability, 0))).EnsureSuccessStatusCode();

    public static void EndSprint(ClockedFactory factory, SprintDto sprint) => factory.Clock.Now = sprint.EndAt;

    public static Task<HttpResponseMessage> Confirm(HttpClient master, SprintDto sprint, Guid questionId,
        bool accepted, string reason = "Criteriul „gata” a fost îndeplinit.") =>
        master.PostAsJsonAsync($"/api/sprints/{sprint.Id}/questions/{questionId}/outcome",
            new ConfirmOutcomeRequest(accepted, reason));

    public static Task<HttpResponseMessage> Appeal(HttpClient member, SprintDto sprint, Guid questionId,
        string reason = "Livrabilul respectă criteriul.") =>
        member.PostAsJsonAsync($"/api/sprints/{sprint.Id}/questions/{questionId}/appeals", new CreateAppealRequest(reason));

    public static async Task<SprintFeedbackDto> Feedback(HttpClient member, SprintDto sprint) =>
        (await member.GetFromJsonAsync<SprintFeedbackDto>($"/api/sprints/{sprint.Id}/feedback"))!;

    public static async Task<SprintDetailsDto> Details(HttpClient client, SprintDto sprint) =>
        (await client.GetFromJsonAsync<SprintDetailsDto>($"/api/sprints/{sprint.Id}"))!;

    public static async Task<List<AppealDto>> Appeals(HttpClient admin, string? status = null) =>
        (await admin.GetFromJsonAsync<List<AppealDto>>("/api/admin/appeals" + (status is null ? "" : "?status=" + status)))!;

    public static Task<HttpResponseMessage> Review(HttpClient admin, Guid appealId, bool admit,
        string reason = "Motivarea administratorului.") =>
        admin.PostAsJsonAsync($"/api/admin/appeals/{appealId}/review", new ReviewAppealRequest(admit, reason));

    private sealed record Reference(Guid Id);
}
