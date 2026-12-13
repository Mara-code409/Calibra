using Calibra.Api.Data;
using Calibra.Api.Domain;
using Calibra.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace Calibra.Api.Services;

public sealed class SprintService(AppDbContext db, AuditService audit, TimeProvider time)
{
    // Testele Sprintului 1 folosesc providerul InMemory, care nu are lock-uri de rând.
    private static readonly SemaphoreSlim InMemoryWriteLock = new(1, 1);

    public async Task<IReadOnlyList<SprintDto>> ListAsync(Guid userId, string role, CancellationToken ct)
    {
        var teams = TeamsFor(userId, role);
        var sprints = await db.Sprints.AsNoTracking().Include(s => s.Team)
            .Where(s => teams.Contains(s.TeamId))
            .Where(s => role == Roles.ScrumMaster || s.Status != SprintStatus.Draft)
            .OrderByDescending(s => s.StartAt).ThenBy(s => s.Name)
            .ToListAsync(ct);

        var now = time.GetUtcNow().UtcDateTime;
        return sprints.Select(s => ToDto(s, s.Team!.Name, now)).ToList();
    }

    public async Task<SprintDetailsDto> GetAsync(Guid sprintId, Guid userId, string role, CancellationToken ct)
    {
        var manage = role == Roles.ScrumMaster;
        var teams = TeamsFor(userId, role);
        var sprint = await db.Sprints.AsNoTracking().Include(s => s.Team)
            .Where(s => teams.Contains(s.TeamId))
            .SingleOrDefaultAsync(s => s.Id == sprintId && (manage || s.Status != SprintStatus.Draft), ct)
            ?? throw NotFound("Sprintul nu a fost găsit.");

        var questions = await db.Questions.AsNoTracking()
            .Where(q => q.SprintId == sprintId && q.Status != QuestionStatus.Deleted)
            .OrderBy(q => q.CreatedAt).ThenBy(q => q.Id)
            .Select(q => new
            {
                q.Id, q.Title, q.Category, q.AssigneeId, AssigneeName = q.Assignee!.FullName,
                q.DoneCriteria, q.Status, q.CancelReason,
                HasPredictions = manage && q.Predictions.Any(),
                HasOutcome = q.Outcome != null,
                Outcome = q.Outcome == null ? null : new OutcomeDto(q.Outcome.Accepted, q.Outcome.Reason ?? "",
                    q.Outcome.Revision, q.Outcome.Confirmer!.FullName, q.Outcome.ConfirmedAt),
                MyPrediction = q.Predictions.Where(p => !manage && p.UserId == userId)
                    .Select(p => new PredictionDto(p.Probability, p.Version, p.LockedAt)).FirstOrDefault(),
            })
            .ToListAsync(ct);

        var now = time.GetUtcNow().UtcDateTime;
        var sprintDto = ToDto(sprint, sprint.Team!.Name, now);
        var canAdd = manage && IsPreparing(sprint, now);
        var canPublish = canAdd && sprint.Status == SprintStatus.Draft
            && questions.Any(q => q.Status == QuestionStatus.Active);
        var canEstimate = !manage && sprint.Status == SprintStatus.Planning && now < sprint.StartAt;
        var canConfirm = manage && EffectiveStatus(sprint, now) == SprintStatus.AwaitingResults;

        return new SprintDetailsDto(sprintDto, questions.Select(q =>
        {
            var active = q.Status == QuestionStatus.Active;
            var prediction = q.MyPrediction is null ? null : q.MyPrediction with
            {
                LockedAt = q.MyPrediction.LockedAt ?? sprintDto.LockedAt,
            };
            return new QuestionDto(q.Id, q.Title, q.Category.ToString(), q.AssigneeId, q.AssigneeName,
                q.DoneCriteria, q.Status.ToString(), q.CancelReason,
                canAdd && active && !q.HasPredictions,
                manage && active && q.HasPredictions && !q.HasOutcome && CanCancel(sprint),
                canEstimate && active, prediction,
                canConfirm && active && !q.HasOutcome, q.Outcome);
        }).ToList(), canPublish, canAdd);
    }

    public async Task<IReadOnlyList<AssigneeDto>> AssigneesAsync(Guid teamId, Guid userId, CancellationToken ct)
    {
        await RequireTeamAsync(teamId, userId, Roles.ScrumMaster, ct);
        return await EligibleAssignees(teamId).OrderBy(m => m.User!.FullName)
            .Select(m => new AssigneeDto(m.UserId, m.User!.FullName)).ToListAsync(ct);
    }

    public async Task<SprintDto> CreateAsync(CreateSprintRequest request, Guid userId, CancellationToken ct)
    {
        await RequireTeamAsync(request.TeamId, userId, Roles.ScrumMaster, ct);
        var now = time.GetUtcNow().UtcDateTime;
        var startAt = request.StartAt!.Value.UtcDateTime;
        var endAt = request.EndAt!.Value.UtcDateTime;
        if (endAt <= startAt)
            throw BadRequest("Data de încheiere trebuie să fie după data de început.");
        if (startAt <= now)
            throw BadRequest("Alege o dată de început în viitor.");

        var teamName = await db.Teams.Where(t => t.Id == request.TeamId).Select(t => t.Name).SingleAsync(ct);
        var sprint = new Sprint
        {
            TeamId = request.TeamId, Name = request.Name.Trim(), StartAt = startAt, EndAt = endAt,
            CreatedAt = now,
        };
        db.Sprints.Add(sprint);
        audit.Add("SPRINT", sprint.Id.ToString(), "CREATE", after: SprintAudit(sprint));
        await db.SaveChangesAsync(ct);
        return ToDto(sprint, teamName, now);
    }

    public Task PublishAsync(Guid sprintId, Guid userId, CancellationToken ct) =>
        WriteAsync(sprintId, userId, Roles.ScrumMaster, async (sprint, now) =>
        {
            if (sprint.Status == SprintStatus.Planning && now < sprint.StartAt) return true;
            if (sprint.Status != SprintStatus.Draft || now >= sprint.StartAt)
                throw Conflict("Doar o ciornă cu data de început în viitor poate fi publicată.");
            var questions = db.Questions.Where(q => q.SprintId == sprint.Id && q.Status == QuestionStatus.Active);
            if (!await questions.AnyAsync(ct))
                throw Conflict("Adaugă cel puțin o întrebare înainte de publicare.");
            var assignees = EligibleAssignees(sprint.TeamId).Select(m => m.UserId);
            if (await questions.AnyAsync(q => !assignees.Contains(q.AssigneeId), ct))
                throw Conflict("Toate întrebările trebuie să aibă un responsabil activ din echipă.");

            var before = SprintAudit(sprint);
            sprint.Status = SprintStatus.Planning;
            audit.Add("SPRINT", sprint.Id.ToString(), "PUBLISH", before, SprintAudit(sprint));
            return true;
        }, ct);

    public Task<Guid> SaveQuestionAsync(Guid sprintId, Guid? questionId, QuestionRequest request,
        Guid userId, CancellationToken ct) =>
        WriteAsync(sprintId, userId, Roles.ScrumMaster, async (sprint, now) =>
        {
            RequirePreparing(sprint, now);
            var category = Enum.GetNames<TaskCategory>()
                .FirstOrDefault(name => string.Equals(name, request.Category.Trim(), StringComparison.OrdinalIgnoreCase));
            if (category is null)
                throw BadRequest("Alege o categorie validă.");
            if (!await EligibleAssignees(sprint.TeamId).AnyAsync(m => m.UserId == request.AssigneeId, ct))
                throw BadRequest("Alege ca responsabil un membru activ din echipa sprintului.");

            var question = questionId is Guid id
                ? await FindQuestionAsync(sprint.Id, id, ct)
                : new Question { SprintId = sprint.Id, CreatedAt = now };
            var before = questionId.HasValue ? QuestionAudit(question) : null;
            if (questionId.HasValue) await RequireNoPredictionsAsync(question, ct);
            question.Title = request.Title.Trim();
            question.Category = Enum.Parse<TaskCategory>(category);
            question.AssigneeId = request.AssigneeId;
            question.DoneCriteria = request.DoneCriteria.Trim();
            if (!questionId.HasValue) db.Questions.Add(question);
            audit.Add("QUESTION", question.Id.ToString(), questionId.HasValue ? "UPDATE" : "CREATE",
                before, QuestionAudit(question));
            return question.Id;
        }, ct);

    public Task DeleteQuestionAsync(Guid sprintId, Guid questionId, Guid userId, CancellationToken ct) =>
        WriteAsync(sprintId, userId, Roles.ScrumMaster, async (sprint, now) =>
        {
            RequirePreparing(sprint, now);
            var question = await FindQuestionAsync(sprint.Id, questionId, ct);
            await RequireNoPredictionsAsync(question, ct);
            var before = QuestionAudit(question);
            question.Status = QuestionStatus.Deleted;
            audit.Add("QUESTION", question.Id.ToString(), "DELETE", before, QuestionAudit(question));
            return true;
        }, ct);

    public Task CancelQuestionAsync(Guid sprintId, Guid questionId, string reason, Guid userId, CancellationToken ct) =>
        WriteAsync(sprintId, userId, Roles.ScrumMaster, async (sprint, _) =>
        {
            var question = await FindQuestionAsync(sprint.Id, questionId, ct);
            if (!CanCancel(sprint) || question.Status != QuestionStatus.Active ||
                !await db.Predictions.AnyAsync(p => p.QuestionId == question.Id, ct))
                throw Conflict("Doar o întrebare activă, cu estimări, poate fi anulată înainte de finalizare.");

            if (await db.Outcomes.AnyAsync(o => o.QuestionId == question.Id, ct))
                throw Conflict("O întrebare cu rezultat confirmat nu mai poate fi anulată. Folosește contestația.");

            var before = QuestionAudit(question);
            question.Status = QuestionStatus.Cancelled;
            question.CancelReason = reason.Trim();
            audit.Add("QUESTION", question.Id.ToString(), "CANCEL", before, QuestionAudit(question));
            await FinalizeIfCompleteAsync(sprint, question.Id, ct);
            return true;
        }, ct);

    public async Task AdvanceScheduleAsync(CancellationToken ct)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var due = await db.Sprints.AsNoTracking()
            .Where(s => (s.Status == SprintStatus.Planning && s.StartAt <= now) ||
                        (s.Status == SprintStatus.Active && s.EndAt <= now))
            .Select(s => s.Id).ToListAsync(ct);

        foreach (var id in due)
        {
            await WriteAsync(id, null, null, (_, _) => Task.FromResult(true), ct);
            db.ChangeTracker.Clear();
        }
    }

    // Serializare per sprint pentru publicare, moderare, estimare și blocare automată.
    internal async Task<T> WriteAsync<T>(Guid sprintId, Guid? userId, string? role,
        Func<Sprint, DateTime, Task<T>> write, CancellationToken ct)
    {
        if (!db.Database.IsRelational())
        {
            await InMemoryWriteLock.WaitAsync(ct);
            try
            {
                var sprint = await db.Sprints.SingleOrDefaultAsync(s => s.Id == sprintId, ct);
                return await SaveAsync(sprint);
            }
            finally { InMemoryWriteLock.Release(); }
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var rows = await db.Sprints.FromSqlInterpolated(
            $"SELECT * FROM \"Sprints\" WHERE \"Id\" = {sprintId} FOR UPDATE").ToListAsync(ct);
        var result = await SaveAsync(rows.SingleOrDefault());
        await tx.CommitAsync(ct);
        return result;

        async Task<T> SaveAsync(Sprint? sprint)
        {
            if (sprint is null || (role == Roles.Member && sprint.Status == SprintStatus.Draft))
                throw NotFound("Sprintul nu a fost găsit.");
            if (userId.HasValue) await RequireTeamAsync(sprint.TeamId, userId.Value, role!, ct);

            var now = time.GetUtcNow().UtcDateTime;
            await ApplyScheduleAsync(sprint, now, ct);
            var value = await write(sprint, now);
            await db.SaveChangesAsync(ct);
            return value;
        }
    }

    internal async Task<Question> FindQuestionAsync(Guid sprintId, Guid questionId, CancellationToken ct) =>
        await db.Questions.SingleOrDefaultAsync(
            q => q.SprintId == sprintId && q.Id == questionId && q.Status != QuestionStatus.Deleted, ct)
        ?? throw NotFound("Întrebarea nu a fost găsită.");

    private async Task ApplyScheduleAsync(Sprint sprint, DateTime now, CancellationToken ct)
    {
        var status = EffectiveStatus(sprint, now);
        if (status == sprint.Status) return;

        if (sprint.Status == SprintStatus.Planning)
        {
            var before = SprintAudit(sprint);
            sprint.Status = SprintStatus.Active;
            sprint.LockedAt = sprint.StartAt;
            var predictions = await db.Predictions
                .Where(p => p.Question!.SprintId == sprint.Id && p.LockedAt == null).ToListAsync(ct);
            foreach (var prediction in predictions) prediction.LockedAt = sprint.StartAt;
            audit.Add("SPRINT", sprint.Id.ToString(), "LOCK_PREDICTIONS", before, SprintAudit(sprint), system: true);
        }

        if (status == SprintStatus.AwaitingResults)
        {
            var before = SprintAudit(sprint);
            sprint.Status = status;
            audit.Add("SPRINT", sprint.Id.ToString(), "END", before, SprintAudit(sprint), system: true);
        }
    }

    internal IQueryable<Guid> TeamsFor(Guid userId, string role) =>
        db.Memberships.Where(m => m.UserId == userId &&
            db.UserRoles.Any(ur => ur.UserId == userId &&
                db.Roles.Any(r => r.Id == ur.RoleId && r.Name == role)))
            .Select(m => m.TeamId);

    internal async Task RequireTeamAsync(Guid teamId, Guid userId, string role, CancellationToken ct)
    {
        if (!await TeamsFor(userId, role).AnyAsync(id => id == teamId, ct))
            throw NotFound("Echipa nu a fost găsită.");
    }

    /// <summary>
    /// Sprintul devine Finalizat când fiecare întrebare activă are rezultat confirmat.
    /// Se apelează în aceeași tranzacție cu modificarea care a rezolvat ultima întrebare
    /// (rezultat confirmat sau întrebare anulată); întrebarea curentă e exclusă din verificare
    /// pentru că modificarea ei nu este încă salvată.
    /// </summary>
    internal async Task FinalizeIfCompleteAsync(Sprint sprint, Guid resolvedQuestionId, CancellationToken ct)
    {
        if (sprint.Status != SprintStatus.AwaitingResults) return;
        var unresolved = await db.Questions.AnyAsync(q => q.SprintId == sprint.Id &&
            q.Status == QuestionStatus.Active && q.Id != resolvedQuestionId && q.Outcome == null, ct);
        if (unresolved) return;

        var before = SprintAudit(sprint);
        sprint.Status = SprintStatus.Finalized;
        audit.Add("SPRINT", sprint.Id.ToString(), "FINALIZE", before, SprintAudit(sprint));
    }

    private IQueryable<Membership> EligibleAssignees(Guid teamId) =>
        db.Memberships.Where(m => m.TeamId == teamId && m.User!.IsActive &&
            db.UserRoles.Any(ur => ur.UserId == m.UserId &&
                db.Roles.Any(r => r.Id == ur.RoleId && r.Name == Roles.Member)));

    private async Task RequireNoPredictionsAsync(Question question, CancellationToken ct)
    {
        if (question.Status != QuestionStatus.Active ||
            await db.Predictions.AnyAsync(p => p.QuestionId == question.Id, ct))
            throw Conflict("O întrebare cu estimări poate fi doar anulată cu motiv.");
    }

    private static bool IsPreparing(Sprint sprint, DateTime now) =>
        (sprint.Status is SprintStatus.Draft or SprintStatus.Planning) && now < sprint.StartAt;

    private static void RequirePreparing(Sprint sprint, DateTime now)
    {
        if (!IsPreparing(sprint, now))
            throw Conflict("Întrebările se pot adăuga, edita sau șterge doar înainte de start.");
    }

    private static bool CanCancel(Sprint sprint) =>
        sprint.Status is SprintStatus.Planning or SprintStatus.Active or SprintStatus.AwaitingResults;

    internal static SprintStatus EffectiveStatus(Sprint sprint, DateTime now) => sprint.Status switch
    {
        SprintStatus.Planning when now >= sprint.EndAt => SprintStatus.AwaitingResults,
        SprintStatus.Planning when now >= sprint.StartAt => SprintStatus.Active,
        SprintStatus.Active when now >= sprint.EndAt => SprintStatus.AwaitingResults,
        _ => sprint.Status,
    };

    internal static SprintDto ToDto(Sprint sprint, string teamName, DateTime now)
    {
        var status = EffectiveStatus(sprint, now);
        var startsAutomatically = sprint.Status == SprintStatus.Planning && now >= sprint.StartAt;
        return new SprintDto(sprint.Id, sprint.TeamId, teamName, sprint.Name, sprint.StartAt, sprint.EndAt,
            status.ToString(), sprint.LockedAt ?? (startsAutomatically ? sprint.StartAt : null));
    }

    private static object SprintAudit(Sprint s) =>
        new { s.Name, s.TeamId, s.StartAt, s.EndAt, Status = s.Status.ToString(), s.LockedAt };

    private static object QuestionAudit(Question q) =>
        new { q.SprintId, q.Title, Category = q.Category.ToString(), q.AssigneeId, q.DoneCriteria,
            Status = q.Status.ToString(), q.CancelReason };

    internal static SprintRuleException NotFound(string message) => new(StatusCodes.Status404NotFound, message);
    internal static SprintRuleException BadRequest(string message) => new(StatusCodes.Status400BadRequest, message);
    internal static SprintRuleException Conflict(string message) => new(StatusCodes.Status409Conflict, message);
    internal static SprintRuleException Forbidden(string message) => new(StatusCodes.Status403Forbidden, message);
}
