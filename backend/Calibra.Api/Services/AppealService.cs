using Calibra.Api.Data;
using Calibra.Api.Domain;
using Calibra.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace Calibra.Api.Services;

/// <summary>Depunerea și soluționarea contestațiilor (SA9, CIC6).</summary>
public sealed class AppealService(AppDbContext db, SprintService sprints, ScoringService scoring, AuditService audit)
{
    public Task<Guid> CreateAsync(Guid sprintId, Guid questionId, CreateAppealRequest request,
        Guid userId, CancellationToken ct) =>
        sprints.WriteAsync(sprintId, userId, Roles.Member, async (sprint, now) =>
        {
            var question = await sprints.FindQuestionAsync(sprint.Id, questionId, ct);
            var outcome = await db.Outcomes.SingleOrDefaultAsync(o => o.QuestionId == question.Id, ct)
                ?? throw SprintService.Conflict("Întrebarea nu are încă un rezultat confirmat.");
            if (await db.Appeals.AnyAsync(a => a.OutcomeId == outcome.Id && a.AuthorId == userId &&
                                               a.OutcomeRevision == outcome.Revision, ct))
                throw SprintService.Conflict("Ai contestat deja această versiune a rezultatului.");

            var reason = request.Reason.Trim();
            if (reason.Length == 0)
                throw SprintService.BadRequest("Motivul contestației este obligatoriu.");

            var appeal = new Appeal
            {
                OutcomeId = outcome.Id,
                AuthorId = userId,
                OutcomeRevision = outcome.Revision,
                Reason = reason,
                CreatedAt = now,
            };
            db.Appeals.Add(appeal);
            audit.Add("APPEAL", appeal.Id.ToString(), "CREATE",
                after: new { appeal.OutcomeId, appeal.OutcomeRevision, appeal.Reason });
            return appeal.Id;
        }, ct);

    public async Task<IReadOnlyList<AppealDto>> ListAsync(string? status, Guid reviewerId, CancellationToken ct)
    {
        var query = db.Appeals.AsNoTracking();
        if (Enum.TryParse<AppealStatus>(status, true, out var parsed))
            query = query.Where(a => a.Status == parsed);

        var rows = await query.OrderByDescending(a => a.CreatedAt).Take(200)
            .Select(a => new
            {
                a.Id,
                SprintId = a.Outcome!.Question!.SprintId,
                SprintName = a.Outcome.Question.Sprint!.Name,
                TeamName = a.Outcome.Question.Sprint.Team!.Name,
                QuestionTitle = a.Outcome.Question.Title,
                a.Outcome.Question.Category,
                OutcomeAccepted = a.Outcome.Accepted,
                OutcomeReason = a.Outcome.Reason ?? "",
                OutcomeRevision = a.Outcome.Revision,
                a.Outcome.ConfirmerId,
                ConfirmerName = a.Outcome.Confirmer!.FullName,
                a.AuthorId,
                AuthorName = a.Author!.FullName,
                a.Reason,
                a.Status,
                a.ReviewReason,
                ReviewerName = a.Reviewer == null ? null : a.Reviewer.FullName,
                a.CreatedAt,
                a.ReviewedAt,
            })
            .ToListAsync(ct);

        return rows.Select(r => new AppealDto(
            r.Id, r.SprintId, r.SprintName, r.TeamName, r.QuestionTitle, r.Category.ToString(),
            r.OutcomeAccepted, r.OutcomeReason, r.OutcomeRevision, r.ConfirmerName,
            r.AuthorName, r.Reason, r.Status.ToString(), r.ReviewReason, r.ReviewerName,
            r.CreatedAt, r.ReviewedAt,
            r.Status == AppealStatus.Pending && r.ConfirmerId != reviewerId && r.AuthorId != reviewerId)).ToList();
    }

    /// <summary>
    /// Admiterea răstoarnă rezultatul, crește versiunea și recalculează recompensele în aceeași tranzacție,
    /// sub blocarea sprintului. Administratorul care a marcat rezultatul nu poate soluționa contestația.
    /// </summary>
    public async Task ReviewAsync(Guid appealId, ReviewAppealRequest request, Guid reviewerId, CancellationToken ct)
    {
        var sprintId = await db.Appeals.Where(a => a.Id == appealId)
            .Select(a => (Guid?)a.Outcome!.Question!.SprintId).SingleOrDefaultAsync(ct)
            ?? throw SprintService.NotFound("Contestația nu a fost găsită.");

        await sprints.WriteAsync(sprintId, null, null, async (sprint, now) =>
        {
            var appeal = await db.Appeals.Include(a => a.Outcome)
                .SingleOrDefaultAsync(a => a.Id == appealId, ct)
                ?? throw SprintService.NotFound("Contestația nu a fost găsită.");
            var outcome = appeal.Outcome!;
            if (appeal.Status != AppealStatus.Pending)
                throw SprintService.Conflict("Contestația a fost deja soluționată.");
            if (outcome.ConfirmerId == reviewerId || appeal.AuthorId == reviewerId)
                throw SprintService.Forbidden(
                    "Conflict de interese: nu poți soluționa o contestație pentru un rezultat marcat sau contestat de tine.");
            if (appeal.OutcomeRevision != outcome.Revision)
                throw SprintService.Conflict("Rezultatul a fost revizuit între timp.");

            var reason = request.Reason.Trim();
            if (reason.Length == 0)
                throw SprintService.BadRequest("Motivul soluționării este obligatoriu.");

            appeal.ReviewerId = reviewerId;
            appeal.ReviewedAt = now;
            appeal.ReviewReason = reason;

            if (!request.Admit!.Value)
            {
                appeal.Status = AppealStatus.Rejected;
                audit.Add("APPEAL", appeal.Id.ToString(), "REJECT",
                    new { Status = AppealStatus.Pending.ToString() },
                    new { Status = appeal.Status.ToString(), appeal.ReviewReason });
                return true;
            }

            var question = await db.Questions.SingleAsync(q => q.Id == outcome.QuestionId, ct);
            var before = new { outcome.Accepted, outcome.Revision, outcome.ConfirmerId, outcome.Reason };

            appeal.Status = AppealStatus.Admitted;
            outcome.Accepted = !outcome.Accepted;
            outcome.Revision++;
            outcome.ConfirmerId = reviewerId;
            outcome.Reason = reason;
            outcome.ConfirmedAt = now;
            var rewards = await scoring.AwardAsync(question, outcome, "APPEAL_ADMITTED", now, ct);

            // Celelalte contestații pentru aceeași versiune au devenit fără obiect.
            var others = await db.Appeals
                .Where(a => a.OutcomeId == outcome.Id && a.Status == AppealStatus.Pending && a.Id != appeal.Id)
                .ToListAsync(ct);
            foreach (var other in others)
            {
                other.Status = AppealStatus.Rejected;
                other.ReviewedAt = now;
                other.ReviewReason = "Rezultatul a fost deja corectat printr-o altă contestație.";
                audit.Add("APPEAL", other.Id.ToString(), "AUTO_CLOSE", system: true);
            }

            if (sprint.Status == SprintStatus.Finalized)
            {
                var sprintBefore = new { Status = sprint.Status.ToString() };
                sprint.Status = SprintStatus.Revised;
                audit.Add("SPRINT", sprint.Id.ToString(), "REVISE", sprintBefore,
                    new { Status = sprint.Status.ToString() });
            }

            audit.Add("OUTCOME", outcome.Id.ToString(), "REVISE", before,
                new { outcome.Accepted, outcome.Revision, outcome.ConfirmerId, outcome.Reason, Rewards = rewards });
            audit.Add("APPEAL", appeal.Id.ToString(), "ADMIT",
                new { Status = AppealStatus.Pending.ToString() },
                new { Status = appeal.Status.ToString(), appeal.ReviewReason });
            return true;
        }, ct);
    }
}
