using Calibra.Api.Data;
using Calibra.Api.Domain;
using Calibra.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace Calibra.Api.Services;

public sealed class PredictionService(AppDbContext db, SprintService sprints, AuditService audit)
{
    public Task<PredictionDto> SaveAsync(Guid sprintId, Guid questionId, Guid userId,
        SavePredictionRequest request, CancellationToken ct) =>
        sprints.WriteAsync(sprintId, userId, Roles.Member, async (sprint, now) =>
        {
            var question = await sprints.FindQuestionAsync(sprint.Id, questionId, ct);
            if (sprint.Status != SprintStatus.Planning || now >= sprint.StartAt)
                throw SprintService.Conflict("Estimările se pot salva doar în planificare, înainte de start.");
            if (question.Status != QuestionStatus.Active)
                throw SprintService.Conflict("Întrebarea a fost anulată.");

            var prediction = await db.Predictions.SingleOrDefaultAsync(
                p => p.QuestionId == question.Id && p.UserId == userId, ct);
            if (request.Version != (prediction?.Version ?? 0))
                throw SprintService.Conflict("Estimarea a fost modificată între timp. Reîncarcă valoarea salvată.");

            var probability = request.Probability!.Value;
            if (prediction is null)
            {
                prediction = new Prediction
                {
                    QuestionId = question.Id, UserId = userId, Probability = probability, CreatedAt = now,
                };
                db.Predictions.Add(prediction);
                audit.Add("PREDICTION", prediction.Id.ToString(), "CREATE", after: new { prediction.Version });
            }
            else if (prediction.Probability != probability)
            {
                var previous = new { prediction.Version };
                prediction.Probability = probability;
                prediction.Version++;
                audit.Add("PREDICTION", prediction.Id.ToString(), "UPDATE", previous, new { prediction.Version });
            }

            return new PredictionDto(prediction.Probability, prediction.Version, prediction.LockedAt);
        }, ct);
}
