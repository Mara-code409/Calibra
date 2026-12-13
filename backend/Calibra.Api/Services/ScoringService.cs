using Calibra.Api.Data;
using Calibra.Api.Domain;
using Calibra.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace Calibra.Api.Services;

/// <summary>O estimare evaluată: categoria sarcinii, Brier curent și punctele totale acordate.</summary>
public record ScoreSample(TaskCategory Category, decimal Brier, decimal Points);

/// <summary>
/// Calculul scorului Brier și al punctelor (SA7, SA8, CIC5). Formulele sunt funcții statice,
/// deterministe, pe <see cref="decimal"/>, ca testele să nu depindă de rotunjiri în virgulă mobilă.
/// </summary>
public sealed class ScoringService(AppDbContext db)
{
    /// <summary>Sub acest număr de observații, media pe categorie este doar orientativă.</summary>
    public const int MinCategoryObservations = 5;

    public const decimal MaxPoints = 10m;
    public const decimal PenaltyFactor = 40m;

    /// <summary>Limitele superioare (exclusiv) ale intervalelor de eroare; ultimul interval merge până la 1.</summary>
    private static readonly decimal[] BinLimits = { 0.10m, 0.25m, 0.50m };

    /// <summary>B = (p − y)², cu p în [0, 1] și y = 1 pentru „acceptată”, 0 pentru „respinsă”.</summary>
    public static decimal Brier(int probability, bool accepted)
    {
        if (probability is < 0 or > 100)
            throw new ArgumentOutOfRangeException(nameof(probability), "Probabilitatea trebuie să fie între 0 și 100.");
        var p = probability / 100m;
        var y = accepted ? 1m : 0m;
        return (p - y) * (p - y);
    }

    /// <summary>P = 10 − 40 × B, rotunjit la două zecimale; 0 pentru sarcinile proprii (doar feedback).</summary>
    public static decimal Points(decimal brier, bool eligible) =>
        eligible ? Math.Round(MaxPoints - PenaltyFactor * brier, 2, MidpointRounding.AwayFromZero) : 0m;

    /// <summary>Doar estimările pentru sarcinile colegilor aduc puncte.</summary>
    public static bool IsEligible(Guid assigneeId, Guid predictorId) => assigneeId != predictorId;

    public static int BinIndex(decimal brier)
    {
        for (var i = 0; i < BinLimits.Length; i++)
            if (brier < BinLimits[i]) return i;
        return BinLimits.Length;
    }

    public static FeedbackSummaryDto Summarize(IEnumerable<ScoreSample> samples)
    {
        var list = samples.ToList();
        var categories = Enum.GetValues<TaskCategory>()
            .Select(category =>
            {
                var rows = list.Where(s => s.Category == category).ToList();
                if (rows.Count == 0) return null;
                var bins = new int[BinLimits.Length + 1];
                foreach (var row in rows) bins[BinIndex(row.Brier)]++;
                return new CategoryStatDto(category.ToString(), rows.Count,
                    Math.Round(rows.Average(r => r.Brier), 4, MidpointRounding.AwayFromZero),
                    rows.Count < MinCategoryObservations, bins);
            })
            .OfType<CategoryStatDto>()
            .ToList();

        return new FeedbackSummaryDto(
            list.Count,
            list.Count == 0 ? null : Math.Round(list.Average(s => s.Brier), 4, MidpointRounding.AwayFromZero),
            list.Sum(s => s.Points),
            categories);
    }

    /// <summary>
    /// Acordă recompensele pentru versiunea curentă a rezultatului. Idempotent: o estimare primește
    /// cel mult un <see cref="RewardEvent"/> per versiune a rezultatului. La o revizuire, evenimentul
    /// nou compensează punctele deja acordate (diferența dintre punctajul recalculat și total),
    /// iar Brier reflectă noua versiune. Apelantul deține blocarea sprintului și salvează tranzacția.
    /// </summary>
    public async Task<int> AwardAsync(Question question, Outcome outcome, string reason, DateTime now,
        CancellationToken ct)
    {
        var predictions = await db.Predictions.Where(p => p.QuestionId == question.Id).ToListAsync(ct);
        var events = await db.RewardEvents.Where(r => r.Prediction!.QuestionId == question.Id).ToListAsync(ct);

        var created = 0;
        foreach (var prediction in predictions)
        {
            var own = events.Where(e => e.PredictionId == prediction.Id).ToList();
            if (own.Any(e => e.OutcomeRevision == outcome.Revision)) continue;

            var brier = Brier(prediction.Probability, outcome.Accepted);
            var target = Points(brier, IsEligible(question.AssigneeId, prediction.UserId));
            db.RewardEvents.Add(new RewardEvent
            {
                PredictionId = prediction.Id,
                OutcomeRevision = outcome.Revision,
                Brier = brier,
                Points = target - own.Sum(e => e.Points),
                Reason = reason,
                CreatedAt = now,
            });
            created++;
        }
        return created;
    }
}
