using Calibra.Api.Data;
using Calibra.Api.Domain;
using Calibra.Api.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Calibra.Tests;

/// <summary>Teste unitare deterministe pentru algoritmul Brier și punctele (CT1).</summary>
public class ScoringTests
{
    [Theory]
    [InlineData(100, true, "0")]
    [InlineData(0, false, "0")]
    [InlineData(0, true, "1")]
    [InlineData(100, false, "1")]
    [InlineData(50, true, "0.25")]
    [InlineData(50, false, "0.25")]
    [InlineData(90, true, "0.01")]
    [InlineData(37, true, "0.3969")]
    [InlineData(37, false, "0.1369")]
    public void Brier_este_patratul_diferentei_dintre_probabilitate_si_rezultat(int probability, bool accepted, string expected) =>
        Assert.Equal(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture),
            ScoringService.Brier(probability, accepted));

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void Brier_refuza_probabilitati_in_afara_intervalului(int probability) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => ScoringService.Brier(probability, true));

    [Theory]
    [InlineData("0", 10)]
    [InlineData("0.25", 0)]
    [InlineData("1", -30)]
    [InlineData("0.04", 8.4)]
    [InlineData("0.16", 3.6)]
    [InlineData("0.3969", -5.88)]
    public void Punctele_urmeaza_formula_10_minus_40_ori_Brier(string brier, double expected) =>
        Assert.Equal((decimal)expected,
            ScoringService.Points(decimal.Parse(brier, System.Globalization.CultureInfo.InvariantCulture), eligible: true));

    [Fact]
    public void Sarcinile_proprii_nu_aduc_puncte() =>
        Assert.Equal(0m, ScoringService.Points(0m, eligible: false));

    [Fact]
    public void Doar_estimarile_pentru_sarcinile_colegilor_sunt_eligibile()
    {
        var ana = Guid.NewGuid();
        Assert.False(ScoringService.IsEligible(ana, ana));
        Assert.True(ScoringService.IsEligible(Guid.NewGuid(), ana));
    }

    [Fact]
    public void Pentru_orice_probabilitate_Brier_si_punctele_raman_in_limite()
    {
        for (var probability = 0; probability <= 100; probability++)
            foreach (var accepted in new[] { true, false })
            {
                var brier = ScoringService.Brier(probability, accepted);
                Assert.InRange(brier, 0m, 1m);
                Assert.InRange(ScoringService.Points(brier, true), -30m, 10m);
                // aceeași intrare dă mereu aceeași ieșire
                Assert.Equal(brier, ScoringService.Brier(probability, accepted));
            }
    }

    [Theory]
    [InlineData("0", 0)]
    [InlineData("0.0999", 0)]
    [InlineData("0.10", 1)]
    [InlineData("0.2499", 1)]
    [InlineData("0.25", 2)]
    [InlineData("0.4999", 2)]
    [InlineData("0.50", 3)]
    [InlineData("1", 3)]
    public void Intervalele_de_eroare_au_limitele_asteptate(string brier, int bin) =>
        Assert.Equal(bin, ScoringService.BinIndex(decimal.Parse(brier, System.Globalization.CultureInfo.InvariantCulture)));

    [Fact]
    public void Sumarul_fara_observatii_nu_are_medie()
    {
        var summary = ScoringService.Summarize(Array.Empty<ScoreSample>());
        Assert.Equal(0, summary.Count);
        Assert.Null(summary.AverageBrier);
        Assert.Equal(0m, summary.TotalPoints);
        Assert.Empty(summary.Categories);
    }

    [Fact]
    public void Sumarul_marcheaza_orientativ_categoriile_sub_prag_si_numara_erorile_pe_intervale()
    {
        var samples = new List<ScoreSample>
        {
            new(TaskCategory.Bug, 0.04m, 8.4m),
            new(TaskCategory.Bug, 0.30m, -2m),
        };
        samples.AddRange(Enumerable.Repeat(new ScoreSample(TaskCategory.Backend, 0.01m, 9.6m),
            ScoringService.MinCategoryObservations));

        var summary = ScoringService.Summarize(samples);

        Assert.Equal(7, summary.Count);
        Assert.Equal(Math.Round((0.04m + 0.30m + 0.01m * 5) / 7, 4), summary.AverageBrier);
        Assert.Equal(8.4m - 2m + 9.6m * 5, summary.TotalPoints);

        var backend = Assert.Single(summary.Categories, c => c.Category == "Backend");
        Assert.False(backend.Indicative);
        Assert.Equal(new[] { 5, 0, 0, 0 }, backend.Bins);

        var bug = Assert.Single(summary.Categories, c => c.Category == "Bug");
        Assert.True(bug.Indicative);
        Assert.Equal(0.17m, bug.AverageBrier);
        Assert.Equal(new[] { 1, 0, 1, 0 }, bug.Bins);
    }

    [Fact]
    public async Task Recompensele_sunt_idempotente_iar_revizuirea_compenseaza_punctele_deja_acordate()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase("scoring-" + Guid.NewGuid()).Options;
        await using var db = new AppDbContext(options);
        var assignee = Guid.NewGuid();
        var colleague = Guid.NewGuid();
        var question = new Question { AssigneeId = assignee, Title = "T", DoneCriteria = "C" };
        var own = new Prediction { QuestionId = question.Id, UserId = assignee, Probability = 90 };
        var other = new Prediction { QuestionId = question.Id, UserId = colleague, Probability = 30 };
        var outcome = new Outcome { QuestionId = question.Id, Accepted = false, Revision = 1 };
        db.AddRange(question, own, other, outcome);
        await db.SaveChangesAsync();

        var service = new ScoringService(db);
        var now = DateTime.UtcNow;

        Assert.Equal(2, await service.AwardAsync(question, outcome, "OUTCOME_CONFIRMED", now, default));
        await db.SaveChangesAsync();
        Assert.Equal(0, await service.AwardAsync(question, outcome, "OUTCOME_CONFIRMED", now, default));
        await db.SaveChangesAsync();
        Assert.Equal(2, await db.RewardEvents.CountAsync());

        var first = await db.RewardEvents.SingleAsync(r => r.PredictionId == other.Id);
        Assert.Equal(0.09m, first.Brier);
        Assert.Equal(6.4m, first.Points);
        Assert.Equal(0m, (await db.RewardEvents.SingleAsync(r => r.PredictionId == own.Id)).Points);

        outcome.Accepted = true;
        outcome.Revision = 2;
        Assert.Equal(2, await service.AwardAsync(question, outcome, "APPEAL_ADMITTED", now, default));
        await db.SaveChangesAsync();
        Assert.Equal(0, await service.AwardAsync(question, outcome, "APPEAL_ADMITTED", now, default));

        var events = await db.RewardEvents.Where(r => r.PredictionId == other.Id).OrderBy(r => r.OutcomeRevision).ToListAsync();
        Assert.Equal(2, events.Count);
        Assert.Equal(0.49m, events[1].Brier);
        Assert.Equal(-16.0m, events[1].Points);
        Assert.Equal(-9.6m, events.Sum(e => e.Points));
        Assert.Equal(0m, (await db.RewardEvents.Where(r => r.PredictionId == own.Id).SumAsync(r => r.Points)));
    }
}
