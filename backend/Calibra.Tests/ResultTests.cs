using System.Net;
using System.Net.Http.Json;
using Calibra.Api.Data;
using Calibra.Api.Dtos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Calibra.Tests;

/// <summary>SA6, SA7, SA8: confirmarea rezultatelor, notificarea, Brier și puncte (CT2).</summary>
public class ResultTests
{
    [Fact]
    public async Task Rezultatul_se_confirma_motivat_doar_dupa_incheiere_si_doar_de_Scrum_Master()
    {
        using var factory = new ClockedFactory();
        using var master = await factory.ClientFor("radu@calibra.test");
        using var member = await factory.ClientFor("ana@calibra.test");
        using var admin = await factory.ClientFor("admin@calibra.test");
        var (teamId, anaId) = await Flow.Me(member);
        var sprint = await Flow.CreateSprint(master, factory, teamId);
        var questionId = await Flow.AddQuestion(master, sprint, anaId);
        await Flow.Publish(master, sprint);
        await Flow.Estimate(member, sprint, questionId, 80);
        var path = $"/api/sprints/{sprint.Id}/questions/{questionId}/outcome";

        Assert.Equal(HttpStatusCode.Conflict, (await Flow.Confirm(master, sprint, questionId, true)).StatusCode);
        Flow.EndSprint(factory, sprint);

        Assert.Equal(HttpStatusCode.Forbidden, (await Flow.Confirm(member, sprint, questionId, true)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Flow.Confirm(admin, sprint, questionId, true)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await master.PostAsJsonAsync(path, new { reason = "Motiv." })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Flow.Confirm(master, sprint, questionId, true, " ")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Flow.Confirm(master, sprint, Guid.NewGuid(), true)).StatusCode);

        var details = await Flow.Details(master, sprint);
        Assert.Equal("AwaitingResults", details.Sprint.Status);
        Assert.True(Assert.Single(details.Questions).CanConfirm);

        Assert.Equal(HttpStatusCode.NoContent, (await Flow.Confirm(master, sprint, questionId, true, "Testele de acceptare trec.")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Flow.Confirm(master, sprint, questionId, false)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await master.PostAsJsonAsync(
            $"/api/sprints/{sprint.Id}/questions/{questionId}/cancel", new CancelQuestionRequest("Prea târziu."))).StatusCode);

        var confirmed = await Flow.Details(member, sprint);
        var question = Assert.Single(confirmed.Questions);
        Assert.False(question.CanConfirm);
        Assert.True(question.Outcome!.Accepted);
        Assert.Equal("Testele de acceptare trec.", question.Outcome.Reason);
        Assert.Equal(1, question.Outcome.Revision);
        Assert.Equal("Radu Ene", question.Outcome.ConfirmerName);
        Assert.Equal("Finalized", confirmed.Sprint.Status);

        var audit = (await admin.GetFromJsonAsync<List<AuditDto>>("/api/admin/audit?take=200"))!;
        var confirm = Assert.Single(audit, a => a.ObjectType == "OUTCOME" && a.Action == "CONFIRM");
        Assert.NotNull(confirm.ActorId);
        Assert.Contains("Testele de acceptare trec.", confirm.AfterJson!);
        Assert.Single(audit, a => a.ObjectId == sprint.Id.ToString() && a.Action == "FINALIZE");
        Assert.All(audit.Where(a => a.ObjectType == "OUTCOME"), a => Assert.DoesNotContain("robability", a.AfterJson ?? ""));
    }

    [Fact]
    public async Task Sprintul_se_finalizeaza_cand_toate_intrebarile_active_au_rezultat_sau_sunt_anulate()
    {
        using var factory = new ClockedFactory();
        using var master = await factory.ClientFor("radu@calibra.test");
        using var ana = await factory.ClientFor("ana@calibra.test");
        using var mihai = await factory.ClientFor("mihai@calibra.test");
        var (teamId, anaId) = await Flow.Me(ana);
        var (_, mihaiId) = await Flow.Me(mihai);
        var sprint = await Flow.CreateSprint(master, factory, teamId);
        var first = await Flow.AddQuestion(master, sprint, anaId, "Prima");
        var second = await Flow.AddQuestion(master, sprint, mihaiId, "A doua");
        var third = await Flow.AddQuestion(master, sprint, mihaiId, "A treia");
        await Flow.Publish(master, sprint);
        await Flow.Estimate(mihai, sprint, third, 40);
        Flow.EndSprint(factory, sprint);

        Assert.Equal(HttpStatusCode.NoContent, (await Flow.Confirm(master, sprint, first, true)).StatusCode);
        Assert.Equal("AwaitingResults", (await Flow.Details(master, sprint)).Sprint.Status);
        Assert.Equal(HttpStatusCode.NoContent, (await Flow.Confirm(master, sprint, second, false)).StatusCode);
        Assert.Equal("AwaitingResults", (await Flow.Details(master, sprint)).Sprint.Status);

        Assert.Equal(HttpStatusCode.NoContent, (await master.PostAsJsonAsync(
            $"/api/sprints/{sprint.Id}/questions/{third}/cancel", new CancelQuestionRequest("Sarcină eliminată."))).StatusCode);
        Assert.Equal("Finalized", (await Flow.Details(master, sprint)).Sprint.Status);
        Assert.Equal(HttpStatusCode.Conflict, (await Flow.Confirm(master, sprint, third, true)).StatusCode);
    }

    [Fact]
    public async Task Scrum_Masterul_este_notificat_pana_cand_toate_rezultatele_sunt_confirmate()
    {
        using var factory = new ClockedFactory();
        using var master = await factory.ClientFor("radu@calibra.test");
        using var member = await factory.ClientFor("ana@calibra.test");
        using var admin = await factory.ClientFor("admin@calibra.test");
        var (teamId, anaId) = await Flow.Me(member);
        var sprint = await Flow.CreateSprint(master, factory, teamId);
        var questionId = await Flow.AddQuestion(master, sprint, anaId);
        await Flow.Publish(master, sprint);

        Assert.Empty((await master.GetFromJsonAsync<List<PendingResultsDto>>("/api/sprints/pending-results"))!);
        Flow.EndSprint(factory, sprint);

        var pending = Assert.Single((await master.GetFromJsonAsync<List<PendingResultsDto>>("/api/sprints/pending-results"))!);
        Assert.Equal(sprint.Id, pending.SprintId);
        Assert.Equal(1, pending.Unresolved);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync("/api/sprints/pending-results")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync("/api/sprints/pending-results")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await Flow.Confirm(master, sprint, questionId, true)).StatusCode);
        Assert.Empty((await master.GetFromJsonAsync<List<PendingResultsDto>>("/api/sprints/pending-results"))!);
    }

    [Fact]
    public async Task Feedbackul_contine_Brier_si_puncte_doar_pentru_sarcinile_colegilor_si_este_privat()
    {
        using var factory = new ClockedFactory();
        using var master = await factory.ClientFor("radu@calibra.test");
        using var ana = await factory.ClientFor("ana@calibra.test");
        using var mihai = await factory.ClientFor("mihai@calibra.test");
        using var ioana = await factory.ClientFor("ioana@calibra.test");
        var (teamId, anaId) = await Flow.Me(ana);
        var (_, mihaiId) = await Flow.Me(mihai);
        var sprint = await Flow.CreateSprint(master, factory, teamId);
        var q1 = await Flow.AddQuestion(master, sprint, anaId, "Sarcina Anei");
        var q2 = await Flow.AddQuestion(master, sprint, mihaiId, "Sarcina lui Mihai");
        await Flow.Publish(master, sprint);
        await Flow.Estimate(ana, sprint, q1, 90);
        await Flow.Estimate(ana, sprint, q2, 20);
        await Flow.Estimate(mihai, sprint, q1, 60);
        await Flow.Estimate(mihai, sprint, q2, 70);
        Flow.EndSprint(factory, sprint);

        Assert.Equal(HttpStatusCode.Forbidden, (await master.GetAsync($"/api/sprints/{sprint.Id}/feedback")).StatusCode);
        var before = await Flow.Feedback(ana, sprint);
        Assert.Empty(before.Items);
        Assert.Equal(2, before.PendingResults);

        (await Flow.Confirm(master, sprint, q1, true)).EnsureSuccessStatusCode();
        (await Flow.Confirm(master, sprint, q2, false)).EnsureSuccessStatusCode();

        var forAna = await Flow.Feedback(ana, sprint);
        Assert.Equal(0, forAna.PendingResults);
        var own = Assert.Single(forAna.Items, i => i.QuestionId == q1);
        Assert.True(own.OwnTask);
        Assert.Equal(0.01m, own.Brier);
        Assert.Equal(0m, own.Points);
        var colleagues = Assert.Single(forAna.Items, i => i.QuestionId == q2);
        Assert.False(colleagues.OwnTask);
        Assert.Equal(20, colleagues.Probability);
        Assert.Equal(0.04m, colleagues.Brier);
        Assert.Equal(8.4m, colleagues.Points);
        Assert.Equal(2, forAna.SprintSummary.Count);
        Assert.Equal(0.025m, forAna.SprintSummary.AverageBrier);
        Assert.Equal(8.4m, forAna.SprintSummary.TotalPoints);
        var backend = Assert.Single(forAna.SprintSummary.Categories);
        Assert.Equal("Backend", backend.Category);
        Assert.True(backend.Indicative);

        var forMihai = await Flow.Feedback(mihai, sprint);
        Assert.Equal(3.6m, forMihai.SprintSummary.TotalPoints);
        Assert.Equal(0.325m, forMihai.SprintSummary.AverageBrier);
        Assert.Equal(3.6m, forMihai.Overall.TotalPoints);
        Assert.Equal(0.49m, Assert.Single(forMihai.Items, i => i.OwnTask).Brier);

        var forIoana = await Flow.Feedback(ioana, sprint);
        Assert.Empty(forIoana.Items);
        Assert.Equal(0m, forIoana.Overall.TotalPoints);
        Assert.Null(forIoana.Overall.AverageBrier);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(4, await db.RewardEvents.CountAsync());
        Assert.Equal(2, await db.RewardEvents.CountAsync(r => r.Points == 0));
    }

    [Fact]
    public async Task Un_sprint_necunoscut_sau_din_alta_echipa_nu_are_feedback()
    {
        using var factory = new ClockedFactory();
        using var member = await factory.ClientFor("ana@calibra.test");

        Assert.Equal(HttpStatusCode.NotFound, (await member.GetAsync($"/api/sprints/{Guid.NewGuid()}/feedback")).StatusCode);
    }
}
