using System.ComponentModel.DataAnnotations;

namespace Calibra.Api.Dtos;

public record CreateSprintRequest(
    Guid TeamId,
    [Required, MaxLength(80)] string Name,
    [Required] DateTimeOffset? StartAt,
    [Required] DateTimeOffset? EndAt);

public record QuestionRequest(
    [Required, MaxLength(200)] string Title,
    [Required] string Category,
    Guid AssigneeId,
    [Required] string DoneCriteria);

public record CancelQuestionRequest([Required] string Reason);

public record SavePredictionRequest(
    [Required, Range(0, 100)] int? Probability,
    [Required, Range(0, int.MaxValue)] int? Version);

public record SprintDto(
    Guid Id, Guid TeamId, string TeamName, string Name, DateTime StartAt, DateTime EndAt,
    string Status, DateTime? LockedAt);

public record SprintDetailsDto(
    SprintDto Sprint, IReadOnlyList<QuestionDto> Questions, bool CanPublish, bool CanAddQuestion);

public record AssigneeDto(Guid Id, string FullName);

public record QuestionDto(
    Guid Id, string Title, string Category, Guid AssigneeId, string AssigneeName, string DoneCriteria,
    string Status, string? CancelReason, bool CanEdit, bool CanCancel, bool CanEstimate,
    PredictionDto? MyPrediction, bool CanConfirm, OutcomeDto? Outcome);

public record PredictionDto(int Probability, int Version, DateTime? LockedAt);
