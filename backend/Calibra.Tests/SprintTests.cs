using System.Net;
using System.Net.Http.Json;
using Calibra.Api.Data;
using Calibra.Api.Domain;
using Calibra.Api.Dtos;
using Calibra.Api.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Calibra.Tests;

public class SprintTests
{
    [Fact]
    public async Task Ciorna_este_vizibila_doar_Scrum_Masterului_din_echipa_si_se_publica_cu_intrebari()
    {
        using var factory = new SprintFactory();
        using var master = await factory.ClientFor("radu@calibra.test");
        using var member = await factory.ClientFor("ana@calibra.test");
        using var admin = await factory.ClientFor("admin@calibra.test");
        var (teamId, assigneeId) = await MemberDetails(member);
        var start = factory.Clock.Now.AddHours(1);
        var request = new CreateSprintRequest(teamId, "Sprint de test", start, start.AddDays(1));

        Assert.Equal(HttpStatusCode.Forbidden, (await member.PostAsJsonAsync("/api/sprints", request)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await master.PostAsJsonAsync("/api/sprints", request with { EndAt = start })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await master.PostAsJsonAsync("/api/sprints",
            request with { TeamId = Guid.NewGuid() })).StatusCode);

        var sprint = await CreateSprint(master, request);
        var path = SprintPath(sprint);
        Assert.Equal("Draft", sprint.Status);
        Assert.Equal(HttpStatusCode.NotFound, (await member.GetAsync(path)).StatusCode);
        Assert.Empty((await member.GetFromJsonAsync<List<SprintDto>>("/api/sprints"))!);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await master.PostAsync(path + "/publish", null)).StatusCode);

        var questionId = await AddQuestion(master, sprint, NewQuestion(assigneeId));
        Assert.Equal(HttpStatusCode.NoContent, (await master.PostAsync(path + "/publish", null)).StatusCode);
        var published = await Details(member, sprint);
        Assert.Equal("Planning", published.Sprint.Status);
        Assert.Equal(questionId, Assert.Single(published.Questions).Id);
        Assert.True(published.Questions[0].CanEstimate);

        var removal = await admin.DeleteAsync($"/api/admin/teams/{teamId}/members/{assigneeId}");
        Assert.Equal(HttpStatusCode.NoContent, removal.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await member.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await member.PutAsJsonAsync(PredictionPath(sprint, questionId),
            new SavePredictionRequest(70, 0))).StatusCode);
    }

    [Fact]
    public async Task Editarea_si_stergerea_sunt_permise_inainte_de_estimari_apoi_ramane_anularea_motivata()
    {
        using var factory = new SprintFactory();
        using var master = await factory.ClientFor("radu@calibra.test");
        using var member = await factory.ClientFor("ana@calibra.test");
        using var admin = await factory.ClientFor("admin@calibra.test");
        var (teamId, assigneeId) = await MemberDetails(member);
        var sprint = await CreateSprint(master, factory, teamId);
        var questionsPath = SprintPath(sprint) + "/questions";
        var question = NewQuestion(assigneeId);
        foreach (var invalid in new[]
        {
            question with { DoneCriteria = " " },
            question with { Category = "999" },
            question with { AssigneeId = Guid.NewGuid() },
        })
            Assert.Equal(HttpStatusCode.BadRequest, (await master.PostAsJsonAsync(questionsPath, invalid)).StatusCode);

        var discardId = await AddQuestion(master, sprint, question);
        Assert.Equal(HttpStatusCode.NoContent, (await master.DeleteAsync(questionsPath + "/" + discardId)).StatusCode);
        Assert.Empty((await Details(master, sprint)).Questions);
        var keptId = await AddQuestion(master, sprint, question);
        var questionPath = questionsPath + "/" + keptId;
        var edited = question with { DoneCriteria = "Testul de acceptare rulează cu succes." };
        Assert.Equal(HttpStatusCode.NoContent, (await master.PutAsJsonAsync(questionPath, edited)).StatusCode);
        Assert.Equal(edited.DoneCriteria, Assert.Single((await Details(master, sprint)).Questions).DoneCriteria);
        (await master.PostAsync(SprintPath(sprint) + "/publish", null)).EnsureSuccessStatusCode();

        var predictionPath = PredictionPath(sprint, keptId);
        (await member.PutAsJsonAsync(predictionPath, new SavePredictionRequest(75, 0))).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict, (await master.PutAsJsonAsync(questionPath, question)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await master.DeleteAsync(questionPath)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await master.PostAsJsonAsync(questionPath + "/cancel",
            new CancelQuestionRequest(" "))).StatusCode);
        const string reason = "Criteriul trebuie reformulat.";
        Assert.Equal(HttpStatusCode.NoContent, (await master.PostAsJsonAsync(questionPath + "/cancel",
            new CancelQuestionRequest(reason))).StatusCode);

        var cancelled = Assert.Single((await Details(member, sprint)).Questions);
        Assert.Equal("Cancelled", cancelled.Status);
        Assert.Equal(reason, cancelled.CancelReason);
        Assert.Equal(75, cancelled.MyPrediction!.Probability);
        Assert.False(cancelled.CanEstimate);
        Assert.Equal(HttpStatusCode.Conflict, (await member.PutAsJsonAsync(predictionPath,
            new SavePredictionRequest(20, 1))).StatusCode);

        var audit = (await admin.GetFromJsonAsync<List<AuditDto>>("/api/admin/audit"))!;
        var entry = Assert.Single(audit, a => a.ObjectId == keptId.ToString() && a.Action == "CANCEL");
        Assert.NotNull(entry.ActorId);
        Assert.Contains("Active", entry.BeforeJson!);
        Assert.Contains("CancelReason", entry.AfterJson!);
        Assert.All(audit.Where(a => a.ObjectType == "PREDICTION"), a => Assert.DoesNotContain("Probability", a.AfterJson!));
    }

    [Fact]
    public async Task Estimarile_accepta_procente_intregi_si_fiecare_membru_isi_vede_doar_propria_estimare()
    {
        using var factory = new SprintFactory();
        using var master = await factory.ClientFor("radu@calibra.test");
        using var member = await factory.ClientFor("ana@calibra.test");
        using var colleague = await factory.ClientFor("mihai@calibra.test");
        var (sprint, questionId) = await PlanningSprint(master, member, factory);
        var path = PredictionPath(sprint, questionId);

        Assert.Equal(HttpStatusCode.Forbidden, (await master.PutAsJsonAsync(path, new SavePredictionRequest(80, 0))).StatusCode);
        foreach (var invalid in new object[] { new { probability = -1, version = 0 }, new { probability = 101, version = 0 },
                     new { probability = 45.5, version = 0 }, new { version = 0 }, new { probability = 0 } })
            Assert.Equal(HttpStatusCode.BadRequest, (await member.PutAsJsonAsync(path, invalid)).StatusCode);

        (await member.PutAsJsonAsync(path, new SavePredictionRequest(0, 0))).EnsureSuccessStatusCode();
        Assert.Equal(0, Assert.Single((await Details(member, sprint)).Questions).MyPrediction!.Probability);
        Assert.Null(Assert.Single((await Details(colleague, sprint)).Questions).MyPrediction);
        Assert.Null(Assert.Single((await Details(master, sprint)).Questions).MyPrediction);

        var update = await member.PutAsJsonAsync(path, new SavePredictionRequest(100, 1));
        update.EnsureSuccessStatusCode();
        var saved = (await update.Content.ReadFromJsonAsync<PredictionDto>())!;
        Assert.Equal(new PredictionDto(100, 2, null), saved);
        Assert.Equal(HttpStatusCode.Conflict, (await member.PutAsJsonAsync(path, new SavePredictionRequest(30, 1))).StatusCode);
    }

    [Fact]
    public async Task Startul_blocheaza_estimarile_la_termen_si_incheierea_asteapta_rezultate()
    {
        using var factory = new SprintFactory();
        using var master = await factory.ClientFor("radu@calibra.test");
        using var member = await factory.ClientFor("ana@calibra.test");
        using var colleague = await factory.ClientFor("mihai@calibra.test");
        var (sprint, questionId) = await PlanningSprint(master, member, factory);
        var path = PredictionPath(sprint, questionId);
        (await member.PutAsJsonAsync(path, new SavePredictionRequest(75, 0))).EnsureSuccessStatusCode();

        factory.Clock.Now = sprint.StartAt;
        var active = await Details(member, sprint);
        Assert.Equal("Active", active.Sprint.Status);
        Assert.False(Assert.Single(active.Questions).CanEstimate);
        Assert.Equal(sprint.StartAt, active.Questions[0].MyPrediction!.LockedAt);
        Assert.Null(Assert.Single((await Details(colleague, sprint)).Questions).MyPrediction);
        Assert.Equal(HttpStatusCode.Conflict, (await member.PutAsJsonAsync(path, new SavePredictionRequest(20, 1))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await colleague.PutAsJsonAsync(path, new SavePredictionRequest(30, 0))).StatusCode);

        await using var scope = factory.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<SprintService>();
        await service.AdvanceScheduleAsync(default);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(sprint.StartAt, (await db.Predictions.SingleAsync(p => p.QuestionId == questionId)).LockedAt);

        factory.Clock.Now = sprint.EndAt;
        await service.AdvanceScheduleAsync(default);
        await service.AdvanceScheduleAsync(default);
        Assert.Equal("AwaitingResults", (await Details(master, sprint)).Sprint.Status);
        var audit = await db.AuditEvents.Where(e => e.ObjectId == sprint.Id.ToString()).ToListAsync();
        Assert.Null(Assert.Single(audit, e => e.Action == "LOCK_PREDICTIONS").ActorId);
        Assert.Null(Assert.Single(audit, e => e.Action == "END").ActorId);
    }

    [Fact]
    public async Task O_singura_cerere_concurenta_poate_salva_aceeasi_versiune()
    {
        using var factory = new SprintFactory();
        using var master = await factory.ClientFor("radu@calibra.test");
        using var member = await factory.ClientFor("ana@calibra.test");
        var (sprint, questionId) = await PlanningSprint(master, member, factory);
        var path = PredictionPath(sprint, questionId);

        foreach (var version in new[] { 0, 1 })
        {
            var responses = await Task.WhenAll(
                member.PutAsJsonAsync(path, new SavePredictionRequest(41 + version, version)),
                member.PutAsJsonAsync(path, new SavePredictionRequest(81 + version, version)));
            var winner = Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
            Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
            var prediction = (await winner.Content.ReadFromJsonAsync<PredictionDto>())!;
            Assert.Equal(version + 1, prediction.Version);
            Assert.Equal(prediction, Assert.Single((await Details(member, sprint)).Questions).MyPrediction);
        }
    }

    private static async Task<(SprintDto Sprint, Guid QuestionId)> PlanningSprint(
        HttpClient master, HttpClient member, SprintFactory factory)
    {
        var (teamId, assigneeId) = await MemberDetails(member);
        var sprint = await CreateSprint(master, factory, teamId);
        var questionId = await AddQuestion(master, sprint, NewQuestion(assigneeId));
        (await master.PostAsync(SprintPath(sprint) + "/publish", null)).EnsureSuccessStatusCode();
        return (sprint, questionId);
    }

    private static async Task<(Guid TeamId, Guid MemberId)> MemberDetails(HttpClient member)
    {
        var user = (await member.GetFromJsonAsync<UserDto>("/api/auth/me"))!;
        return (Assert.Single(user.Teams).Id, user.Id);
    }

    private static Task<SprintDto> CreateSprint(HttpClient master, SprintFactory factory, Guid teamId) =>
        CreateSprint(master, new CreateSprintRequest(teamId, "Sprint de test",
            factory.Clock.Now.AddHours(1), factory.Clock.Now.AddDays(1)));

    private static async Task<SprintDto> CreateSprint(HttpClient master, CreateSprintRequest request)
    {
        var result = await master.PostAsJsonAsync("/api/sprints", request);
        Assert.Equal(HttpStatusCode.Created, result.StatusCode);
        return (await result.Content.ReadFromJsonAsync<SprintDto>())!;
    }

    private static async Task<Guid> AddQuestion(HttpClient master, SprintDto sprint, QuestionRequest question)
    {
        var result = await master.PostAsJsonAsync(SprintPath(sprint) + "/questions", question);
        Assert.Equal(HttpStatusCode.Created, result.StatusCode);
        return (await result.Content.ReadFromJsonAsync<QuestionReference>())!.Id;
    }

    private static async Task<SprintDetailsDto> Details(HttpClient client, SprintDto sprint) =>
        (await client.GetFromJsonAsync<SprintDetailsDto>(SprintPath(sprint)))!;

    private static string SprintPath(SprintDto sprint) => $"/api/sprints/{sprint.Id}";
    private static string PredictionPath(SprintDto sprint, Guid id) => $"{SprintPath(sprint)}/questions/{id}/prediction";
    private static QuestionRequest NewQuestion(Guid assigneeId) =>
        new("Login API", "Backend", assigneeId, "Autentificarea respectă criteriile de acceptare.");

    private sealed record QuestionReference(Guid Id);

    private sealed class SprintFactory : CalibraFactory
    {
        public TestClock Clock { get; } = new();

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

    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
