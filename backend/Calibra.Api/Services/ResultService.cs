using Calibra.Api.Data;
using Calibra.Api.Domain;
using Calibra.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace Calibra.Api.Services;

/// <summary>Confirmarea rezultatelor (SA6), notificarea Scrum Masterului și feedbackul personal (SA7, SA8).</summary>
public sealed class ResultService(
    AppDbContext db, SprintService sprints, ScoringService scoring, AuditService audit, TimeProvider time)
{
    public Task ConfirmAsync(Guid sprintId, Guid questionId, ConfirmOutcomeRequest request,
        Guid userId, CancellationToken ct) =>
        sprints.WriteAsync(sprintId, userId, Roles.ScrumMaster, async (sprint, now) =>
        {
            var question = await sprints.FindQuestionAsync(sprint.Id, questionId, ct);
            if (sprint.Status != SprintStatus.AwaitingResults)
                throw SprintService.Conflict("Rezultatele se confirmă doar după încheierea sprintului.");
            if (question.Status != QuestionStatus.Active)
                throw SprintService.Conflict("O întrebare anulată nu are rezultat.");
            if (await db.Outcomes.AnyAsync(o => o.QuestionId == question.Id, ct))
                throw SprintService.Conflict("Rezultatul a fost deja confirmat. O corecție se face prin contestație.");

            var reason = request.Reason.Trim();
            if (reason.Length == 0)
                throw SprintService.BadRequest("Motivul confirmării este obligatoriu.");

            var outcome = new Outcome
            {
                QuestionId = question.Id,
                Accepted = request.Accepted!.Value,
                ConfirmerId = userId,
                Reason = reason,
                Revision = 1,
                ConfirmedAt = now,
            };
            db.Outcomes.Add(outcome);
            var rewards = await scoring.AwardAsync(question, outcome, "OUTCOME_CONFIRMED", now, ct);

            // Jurnalul păstrează autorul, data și motivul (SA6), dar nu probabilitățile individuale.
            audit.Add("OUTCOME", outcome.Id.ToString(), "CONFIRM", after: new
            {
                outcome.QuestionId, Accepted = outcome.Accepted, outcome.Reason, outcome.Revision, Rewards = rewards,
            });
            await sprints.FinalizeIfCompleteAsync(sprint, question.Id, ct);
            return true;
        }, ct);

    /// <summary>Sprinturile încheiate ale echipelor Scrum Masterului care mai au rezultate de confirmat.</summary>
    public async Task<IReadOnlyList<PendingResultsDto>> PendingAsync(Guid userId, CancellationToken ct)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var teams = sprints.TeamsFor(userId, Roles.ScrumMaster);
        var rows = await db.Sprints.AsNoTracking()
            .Where(s => teams.Contains(s.TeamId) && s.EndAt <= now &&
                        (s.Status == SprintStatus.Planning || s.Status == SprintStatus.Active ||
                         s.Status == SprintStatus.AwaitingResults))
            .OrderBy(s => s.EndAt)
            .Select(s => new
            {
                s.Id, s.Name, TeamName = s.Team!.Name, s.EndAt,
                Total = s.Questions.Count(q => q.Status == QuestionStatus.Active),
                Resolved = s.Questions.Count(q => q.Status == QuestionStatus.Active && q.Outcome != null),
            })
            .ToListAsync(ct);

        return rows.Where(r => r.Total > r.Resolved)
            .Select(r => new PendingResultsDto(r.Id, r.Name, r.TeamName, r.EndAt, r.Total - r.Resolved, r.Total))
            .ToList();
    }

    /// <summary>Feedbackul personal pentru un sprint: Brier, puncte și analiza pe categorii (vizibile doar autorului).</summary>
    public async Task<SprintFeedbackDto> FeedbackAsync(Guid sprintId, Guid userId, CancellationToken ct)
    {
        var teams = sprints.TeamsFor(userId, Roles.Member);
        var sprint = await db.Sprints.AsNoTracking().Include(s => s.Team)
            .Where(s => teams.Contains(s.TeamId) && s.Status != SprintStatus.Draft)
            .SingleOrDefaultAsync(s => s.Id == sprintId, ct)
            ?? throw SprintService.NotFound("Sprintul nu a fost găsit.");
        var now = time.GetUtcNow().UtcDateTime;

        var rows = await db.Predictions.AsNoTracking()
            .Where(p => p.UserId == userId && p.Question!.SprintId == sprintId &&
                        p.Question.Status == QuestionStatus.Active && p.Question.Outcome != null)
            .OrderBy(p => p.Question!.CreatedAt).ThenBy(p => p.Question!.Id)
            .Select(p => new
            {
                PredictionId = p.Id,
                QuestionId = p.Question!.Id,
                p.Question.Title,
                p.Question.Category,
                p.Question.AssigneeId,
                AssigneeName = p.Question.Assignee!.FullName,
                p.Probability,
                OutcomeId = p.Question.Outcome!.Id,
                p.Question.Outcome.Accepted,
                OutcomeReason = p.Question.Outcome.Reason ?? "",
                p.Question.Outcome.Revision,
            })
            .ToListAsync(ct);

        var predictionIds = rows.Select(r => r.PredictionId).ToList();
        var events = await db.RewardEvents.AsNoTracking()
            .Where(e => predictionIds.Contains(e.PredictionId))
            .Select(e => new { e.PredictionId, e.OutcomeRevision, e.Brier, e.Points })
            .ToListAsync(ct);
        var outcomeIds = rows.Select(r => r.OutcomeId).ToList();
        var appeals = await db.Appeals.AsNoTracking()
            .Where(a => a.AuthorId == userId && outcomeIds.Contains(a.OutcomeId))
            .OrderBy(a => a.CreatedAt)
            .ToListAsync(ct);

        var items = new List<FeedbackItemDto>();
        var samples = new List<ScoreSample>();
        foreach (var row in rows)
        {
            var own = events.Where(e => e.PredictionId == row.PredictionId).ToList();
            var latest = own.OrderByDescending(e => e.OutcomeRevision).FirstOrDefault();
            // Evenimentele se creează odată cu rezultatul; dacă lipsesc, valorile se calculează din aceleași formule.
            var brier = latest?.Brier ?? ScoringService.Brier(row.Probability, row.Accepted);
            var points = own.Count > 0
                ? own.Sum(e => e.Points)
                : ScoringService.Points(brier, ScoringService.IsEligible(row.AssigneeId, userId));

            var outcomeAppeals = appeals.Where(a => a.OutcomeId == row.OutcomeId).ToList();
            var mine = outcomeAppeals.LastOrDefault();
            var canAppeal = outcomeAppeals.All(a => a.OutcomeRevision != row.Revision);

            items.Add(new FeedbackItemDto(
                row.QuestionId, row.Title, row.Category.ToString(), row.AssigneeName,
                !ScoringService.IsEligible(row.AssigneeId, userId), row.Probability, row.Accepted,
                row.OutcomeReason, row.Revision, brier, points, canAppeal,
                mine is null ? null : new AppealSummaryDto(mine.Id, mine.Status.ToString(), mine.Reason,
                    mine.ReviewReason, mine.OutcomeRevision, mine.CreatedAt)));
            samples.Add(new ScoreSample(row.Category, brier, points));
        }

        var pending = await db.Questions.CountAsync(
            q => q.SprintId == sprintId && q.Status == QuestionStatus.Active && q.Outcome == null, ct);
        return new SprintFeedbackDto(
            SprintService.ToDto(sprint, sprint.Team!.Name, now), items, pending,
            ScoringService.Summarize(samples), await OverallAsync(userId, ct));
    }

    private async Task<FeedbackSummaryDto> OverallAsync(Guid userId, CancellationToken ct)
    {
        var events = await db.RewardEvents.AsNoTracking()
            .Where(e => e.Prediction!.UserId == userId)
            .Select(e => new
            {
                e.PredictionId, e.OutcomeRevision, e.Brier, e.Points,
                Category = e.Prediction!.Question!.Category,
            })
            .ToListAsync(ct);

        var samples = events.GroupBy(e => e.PredictionId)
            .Select(group => new ScoreSample(
                group.First().Category,
                group.OrderByDescending(e => e.OutcomeRevision).First().Brier,
                group.Sum(e => e.Points)));
        return ScoringService.Summarize(samples);
    }
}
