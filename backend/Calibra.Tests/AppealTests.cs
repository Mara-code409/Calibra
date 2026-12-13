using System.Net;
using System.Net.Http.Json;
using Calibra.Api.Data;
using Calibra.Api.Dtos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Calibra.Tests;

/// <summary>SA9, SP3: contestații, recalculare tranzacțională și idempotență (CT2).</summary>
public class AppealTests
{
    private sealed record Scene(
        ClockedFactory Factory, HttpClient Master, HttpClient Ana, HttpClient Mihai, HttpClient Ioana,
        HttpClient Admin, SprintDto Sprint, Guid QuestionId) : IDisposable
    {
        public void Dispose()
        {
            Master.Dispose(); Ana.Dispose(); Mihai.Dispose(); Ioana.Dispose(); Admin.Dispose(); Factory.Dispose();
        }
    }

    /// <summary>Ana răspunde de sarcină și o estimează cu 90%; Mihai o estimează cu 30%; rezultatul: respinsă.</summary>
    private static async Task<Scene> ConfirmedRejectedScene()
    {
        var factory = new ClockedFactory();
        var master = await factory.ClientFor("radu@calibra.test");
        var ana = await factory.ClientFor("ana@calibra.test");
        var mihai = await factory.ClientFor("mihai@calibra.test");
        var ioana = await factory.ClientFor("ioana@calibra.test");
        var admin = await factory.ClientFor("admin@calibra.test");
        var (teamId, anaId) = await Flow.Me(ana);
        var sprint = await Flow.CreateSprint(master, factory, teamId);
        var questionId = await Flow.AddQuestion(master, sprint, anaId);
        await Flow.Publish(master, sprint);
        await Flow.Estimate(ana, sprint, questionId, 90);
        await Flow.Estimate(mihai, sprint, questionId, 30);
        Flow.EndSprint(factory, sprint);
        (await Flow.Confirm(master, sprint, questionId, false, "Lipsesc testele cerute.")).EnsureSuccessStatusCode();
        return new Scene(factory, master, ana, mihai, ioana, admin, sprint, questionId);
    }

    [Fact]
    public async Task Contestatia_cere_rezultat_confirmat_motiv_si_rol_de_membru_si_nu_se_repeta()
    {
        using var scene = await ConfirmedRejectedScene();
        var s = scene.Sprint;

        Assert.Equal(HttpStatusCode.BadRequest, (await Flow.Appeal(scene.Mihai, s, scene.QuestionId, " ")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Flow.Appeal(scene.Master, s, scene.QuestionId)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Flow.Appeal(scene.Admin, s, scene.QuestionId)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Flow.Appeal(scene.Mihai, s, Guid.NewGuid())).StatusCode);

        Assert.Equal(HttpStatusCode.Created, (await Flow.Appeal(scene.Mihai, s, scene.QuestionId)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Flow.Appeal(scene.Mihai, s, scene.QuestionId)).StatusCode);

        var item = Assert.Single((await Flow.Feedback(scene.Mihai, s)).Items);
        Assert.False(item.CanAppeal);
        Assert.Equal("Pending", item.MyAppeal!.Status);
        Assert.Null((await Flow.Feedback(scene.Ioana, s)).Items.FirstOrDefault()?.MyAppeal);

        var pending = Assert.Single(await Flow.Appeals(scene.Admin, "Pending"));
        Assert.Equal("Mihai Stan", pending.AuthorName);
        Assert.Equal("Radu Ene", pending.ConfirmerName);
        Assert.False(pending.OutcomeAccepted);
        Assert.True(pending.CanReview);
        Assert.Equal(HttpStatusCode.Forbidden, (await scene.Master.GetAsync("/api/admin/appeals")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await scene.Mihai.GetAsync("/api/admin/appeals")).StatusCode);
    }

    [Fact]
    public async Task Admiterea_rastoarna_rezultatul_recalculeaza_Brier_si_compenseaza_punctele_fara_dubluri()
    {
        using var scene = await ConfirmedRejectedScene();
        var s = scene.Sprint;
        var beforeAppeal = (await Flow.Feedback(scene.Mihai, s)).Items.Single();
        Assert.Equal(0.09m, beforeAppeal.Brier);
        Assert.Equal(6.4m, beforeAppeal.Points);

        (await Flow.Appeal(scene.Mihai, s, scene.QuestionId, "Testele există în PR-ul fuzionat.")).EnsureSuccessStatusCode();
        var appealId = Assert.Single(await Flow.Appeals(scene.Admin, "Pending")).Id;

        Assert.Equal(HttpStatusCode.BadRequest, (await Flow.Review(scene.Admin, appealId, true, " ")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Flow.Review(scene.Admin, Guid.NewGuid(), true)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Flow.Review(scene.Master, appealId, true)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Flow.Review(scene.Mihai, appealId, true)).StatusCode);
        Assert.Equal("Finalized", (await Flow.Details(scene.Master, s)).Sprint.Status);

        Assert.Equal(HttpStatusCode.NoContent, (await Flow.Review(scene.Admin, appealId, true, "Testele au fost găsite.")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Flow.Review(scene.Admin, appealId, true)).StatusCode);

        var mihai = await Flow.Feedback(scene.Mihai, s);
        var item = Assert.Single(mihai.Items);
        Assert.True(item.Accepted);
        Assert.Equal(2, item.OutcomeRevision);
        Assert.Equal(0.49m, item.Brier);
        Assert.Equal(-9.6m, item.Points);
        Assert.Equal(-9.6m, mihai.Overall.TotalPoints);
        Assert.Equal("Admitted", item.MyAppeal!.Status);
        Assert.True(item.CanAppeal);

        var ana = Assert.Single((await Flow.Feedback(scene.Ana, s)).Items);
        Assert.Equal(0.01m, ana.Brier);
        Assert.Equal(0m, ana.Points);

        var details = await Flow.Details(scene.Ana, s);
        Assert.Equal("Revised", details.Sprint.Status);
        var outcome = Assert.Single(details.Questions).Outcome!;
        Assert.True(outcome.Accepted);
        Assert.Equal("Testele au fost găsite.", outcome.Reason);

        await using var scope = scene.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(4, await db.RewardEvents.CountAsync());
        Assert.Equal(new[] { 1, 2 }, await db.RewardEvents.Select(r => r.OutcomeRevision)
            .Distinct().OrderBy(r => r).ToListAsync());

        var audit = (await scene.Admin.GetFromJsonAsync<List<AuditDto>>("/api/admin/audit?take=200"))!;
        Assert.Single(audit, a => a.ObjectType == "OUTCOME" && a.Action == "REVISE");
        Assert.Single(audit, a => a.ObjectType == "APPEAL" && a.Action == "ADMIT");
        Assert.Single(audit, a => a.ObjectType == "SPRINT" && a.Action == "REVISE");
    }

    [Fact]
    public async Task Respingerea_pastreaza_rezultatul_iar_o_noua_versiune_poate_fi_contestata_din_nou()
    {
        using var scene = await ConfirmedRejectedScene();
        var s = scene.Sprint;
        (await Flow.Appeal(scene.Mihai, s, scene.QuestionId)).EnsureSuccessStatusCode();
        var appealId = Assert.Single(await Flow.Appeals(scene.Admin, "Pending")).Id;

        Assert.Equal(HttpStatusCode.NoContent, (await Flow.Review(scene.Admin, appealId, false, "Rezultatul este corect.")).StatusCode);

        var item = Assert.Single((await Flow.Feedback(scene.Mihai, s)).Items);
        Assert.Equal("Rejected", item.MyAppeal!.Status);
        Assert.Equal("Rezultatul este corect.", item.MyAppeal.ReviewReason);
        Assert.False(item.Accepted);
        Assert.Equal(1, item.OutcomeRevision);
        Assert.Equal(6.4m, item.Points);
        Assert.False(item.CanAppeal);
        Assert.Equal("Finalized", (await Flow.Details(scene.Master, s)).Sprint.Status);
        Assert.Empty(await Flow.Appeals(scene.Admin, "Pending"));
        Assert.Single(await Flow.Appeals(scene.Admin, "Rejected"));
    }

    [Fact]
    public async Task Admiterea_unei_contestatii_inchide_celelalte_contestatii_pentru_aceeasi_versiune()
    {
        using var scene = await ConfirmedRejectedScene();
        var s = scene.Sprint;
        (await Flow.Appeal(scene.Mihai, s, scene.QuestionId)).EnsureSuccessStatusCode();
        (await Flow.Appeal(scene.Ioana, s, scene.QuestionId)).EnsureSuccessStatusCode();
        var pending = await Flow.Appeals(scene.Admin, "Pending");
        Assert.Equal(2, pending.Count);
        var admitted = pending.Single(a => a.AuthorName == "Ioana Marin");

        (await Flow.Review(scene.Admin, admitted.Id, true)).EnsureSuccessStatusCode();

        var all = await Flow.Appeals(scene.Admin);
        Assert.Equal("Admitted", all.Single(a => a.Id == admitted.Id).Status);
        var closed = all.Single(a => a.AuthorName == "Mihai Stan");
        Assert.Equal("Rejected", closed.Status);
        Assert.Contains("deja corectat", closed.ReviewReason);
        Assert.False(closed.CanReview);
        Assert.Equal(HttpStatusCode.Conflict, (await Flow.Review(scene.Admin, closed.Id, true)).StatusCode);
    }

    [Fact]
    public async Task Administratorul_care_a_marcat_rezultatul_nu_poate_solutiona_contestatia()
    {
        using var scene = await ConfirmedRejectedScene();
        (await Flow.Appeal(scene.Mihai, scene.Sprint, scene.QuestionId)).EnsureSuccessStatusCode();
        var (_, adminId) = await Flow.Me(scene.Admin);

        await using (var scope = scene.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            (await db.Outcomes.SingleAsync()).ConfirmerId = adminId;
            await db.SaveChangesAsync();
        }

        var appeal = Assert.Single(await Flow.Appeals(scene.Admin, "Pending"));
        Assert.False(appeal.CanReview);
        Assert.Equal(HttpStatusCode.Forbidden, (await Flow.Review(scene.Admin, appeal.Id, true)).StatusCode);
        Assert.Single(await Flow.Appeals(scene.Admin, "Pending"));
    }

    [Fact]
    public async Task Doua_solutionari_simultane_ale_aceleiasi_contestatii_produc_o_singura_recalculare()
    {
        using var scene = await ConfirmedRejectedScene();
        (await Flow.Appeal(scene.Mihai, scene.Sprint, scene.QuestionId)).EnsureSuccessStatusCode();
        var appealId = Assert.Single(await Flow.Appeals(scene.Admin, "Pending")).Id;

        var responses = await Task.WhenAll(
            Flow.Review(scene.Admin, appealId, true, "Prima soluționare."),
            Flow.Review(scene.Admin, appealId, true, "A doua soluționare."));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.NoContent);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        await using var scope = scene.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(4, await db.RewardEvents.CountAsync());
        Assert.Equal(2, (await db.Outcomes.SingleAsync()).Revision);
        Assert.Equal(-9.6m, await db.RewardEvents.Where(r => r.Prediction!.Probability == 30).SumAsync(r => r.Points));
    }
}
