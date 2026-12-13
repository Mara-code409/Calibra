using System.Security.Claims;
using Calibra.Api.Domain;
using Calibra.Api.Dtos;
using Calibra.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Calibra.Api.Controllers;

[ApiController]
[Route("api/sprints")]
[Authorize(Roles = Roles.Member + "," + Roles.ScrumMaster)]
[SprintRuleFilter]
public sealed class SprintsController(
    SprintService sprints, PredictionService predictions, ResultService results, AppealService appeals) : ControllerBase
{
    private Guid UserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string Role => User.IsInRole(Roles.ScrumMaster) ? Roles.ScrumMaster : Roles.Member;

    [HttpGet]
    public Task<IReadOnlyList<SprintDto>> List(CancellationToken ct) =>
        sprints.ListAsync(UserId, Role, ct);

    [HttpGet("{sprintId:guid}")]
    public Task<SprintDetailsDto> Get(Guid sprintId, CancellationToken ct) =>
        sprints.GetAsync(sprintId, UserId, Role, ct);

    /// <summary>Notificarea Scrum Masterului: sprinturi încheiate cu rezultate neconfirmate (SA6).</summary>
    [HttpGet("pending-results")]
    [Authorize(Roles = Roles.ScrumMaster)]
    public Task<IReadOnlyList<PendingResultsDto>> PendingResults(CancellationToken ct) =>
        results.PendingAsync(UserId, ct);

    [HttpGet("{sprintId:guid}/feedback")]
    [Authorize(Roles = Roles.Member)]
    public Task<SprintFeedbackDto> Feedback(Guid sprintId, CancellationToken ct) =>
        results.FeedbackAsync(sprintId, UserId, ct);

    [HttpGet("assignees/{teamId:guid}")]
    [Authorize(Roles = Roles.ScrumMaster)]
    public Task<IReadOnlyList<AssigneeDto>> Assignees(Guid teamId, CancellationToken ct) =>
        sprints.AssigneesAsync(teamId, UserId, ct);

    [HttpPost]
    [Authorize(Roles = Roles.ScrumMaster)]
    public async Task<ActionResult<SprintDto>> Create(CreateSprintRequest request, CancellationToken ct)
    {
        var sprint = await sprints.CreateAsync(request, UserId, ct);
        return CreatedAtAction(nameof(Get), new { sprintId = sprint.Id }, sprint);
    }

    [HttpPost("{sprintId:guid}/publish")]
    [Authorize(Roles = Roles.ScrumMaster)]
    public async Task<IActionResult> Publish(Guid sprintId, CancellationToken ct)
    {
        await sprints.PublishAsync(sprintId, UserId, ct);
        return NoContent();
    }

    [HttpPost("{sprintId:guid}/questions")]
    [Authorize(Roles = Roles.ScrumMaster)]
    public async Task<IActionResult> AddQuestion(Guid sprintId, QuestionRequest request, CancellationToken ct)
    {
        var questionId = await sprints.SaveQuestionAsync(sprintId, null, request, UserId, ct);
        return CreatedAtAction(nameof(Get), new { sprintId }, new { id = questionId });
    }

    [HttpPut("{sprintId:guid}/questions/{questionId:guid}")]
    [Authorize(Roles = Roles.ScrumMaster)]
    public async Task<IActionResult> EditQuestion(Guid sprintId, Guid questionId, QuestionRequest request, CancellationToken ct)
    {
        await sprints.SaveQuestionAsync(sprintId, questionId, request, UserId, ct);
        return NoContent();
    }

    [HttpDelete("{sprintId:guid}/questions/{questionId:guid}")]
    [Authorize(Roles = Roles.ScrumMaster)]
    public async Task<IActionResult> DeleteQuestion(Guid sprintId, Guid questionId, CancellationToken ct)
    {
        await sprints.DeleteQuestionAsync(sprintId, questionId, UserId, ct);
        return NoContent();
    }

    [HttpPost("{sprintId:guid}/questions/{questionId:guid}/cancel")]
    [Authorize(Roles = Roles.ScrumMaster)]
    public async Task<IActionResult> CancelQuestion(Guid sprintId, Guid questionId, CancelQuestionRequest request, CancellationToken ct)
    {
        await sprints.CancelQuestionAsync(sprintId, questionId, request.Reason, UserId, ct);
        return NoContent();
    }

    [HttpPut("{sprintId:guid}/questions/{questionId:guid}/prediction")]
    [Authorize(Roles = Roles.Member)]
    public Task<PredictionDto> SavePrediction(Guid sprintId, Guid questionId, SavePredictionRequest request, CancellationToken ct) =>
        predictions.SaveAsync(sprintId, questionId, UserId, request, ct);

    [HttpPost("{sprintId:guid}/questions/{questionId:guid}/outcome")]
    [Authorize(Roles = Roles.ScrumMaster)]
    public async Task<IActionResult> ConfirmOutcome(Guid sprintId, Guid questionId, ConfirmOutcomeRequest request, CancellationToken ct)
    {
        await results.ConfirmAsync(sprintId, questionId, request, UserId, ct);
        return NoContent();
    }

    [HttpPost("{sprintId:guid}/questions/{questionId:guid}/appeals")]
    [Authorize(Roles = Roles.Member)]
    public async Task<IActionResult> CreateAppeal(Guid sprintId, Guid questionId, CreateAppealRequest request, CancellationToken ct)
    {
        var id = await appeals.CreateAsync(sprintId, questionId, request, UserId, ct);
        return StatusCode(StatusCodes.Status201Created, new { id });
    }
}
