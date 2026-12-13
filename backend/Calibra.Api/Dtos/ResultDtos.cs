using System.ComponentModel.DataAnnotations;

namespace Calibra.Api.Dtos;

// ---------- SA6: confirmarea rezultatelor ----------

public record ConfirmOutcomeRequest(
    [Required] bool? Accepted,
    [Required, MaxLength(1000)] string Reason);

public record OutcomeDto(bool Accepted, string Reason, int Revision, string ConfirmerName, DateTime ConfirmedAt);

/// <summary>Notificarea Scrum Masterului: un sprint încheiat cu rezultate încă neconfirmate.</summary>
public record PendingResultsDto(
    Guid SprintId, string SprintName, string TeamName, DateTime EndAt, int Unresolved, int Total);

// ---------- SA7 / SA8: feedback personal, Brier și puncte ----------

public record AppealSummaryDto(
    Guid Id, string Status, string Reason, string? ReviewReason, int OutcomeRevision, DateTime CreatedAt);

public record FeedbackItemDto(
    Guid QuestionId, string Title, string Category, string AssigneeName, bool OwnTask,
    int Probability, bool Accepted, string OutcomeReason, int OutcomeRevision,
    decimal Brier, decimal Points, bool CanAppeal, AppealSummaryDto? MyAppeal);

/// <summary>Statistica pe o categorie; Indicative = prea puține observații pentru o concluzie statistică.</summary>
public record CategoryStatDto(
    string Category, int Count, decimal AverageBrier, bool Indicative, IReadOnlyList<int> Bins);

public record FeedbackSummaryDto(
    int Count, decimal? AverageBrier, decimal TotalPoints, IReadOnlyList<CategoryStatDto> Categories);

public record SprintFeedbackDto(
    SprintDto Sprint, IReadOnlyList<FeedbackItemDto> Items, int PendingResults,
    FeedbackSummaryDto SprintSummary, FeedbackSummaryDto Overall);

// ---------- SA9: contestații ----------

public record CreateAppealRequest([Required, MaxLength(1000)] string Reason);

public record ReviewAppealRequest([Required] bool? Admit, [Required, MaxLength(1000)] string Reason);

public record AppealDto(
    Guid Id, Guid SprintId, string SprintName, string TeamName, string QuestionTitle, string Category,
    bool OutcomeAccepted, string OutcomeReason, int OutcomeRevision, string ConfirmerName,
    string AuthorName, string Reason, string Status, string? ReviewReason, string? ReviewerName,
    DateTime CreatedAt, DateTime? ReviewedAt, bool CanReview);
