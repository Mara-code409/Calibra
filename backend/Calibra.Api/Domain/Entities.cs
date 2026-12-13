using Microsoft.AspNetCore.Identity;

namespace Calibra.Api.Domain;

/// <summary>Rolurile globale ale aplicației (raport de proiectare, cap. 2).</summary>
public static class Roles
{
    public const string Member = "MEMBER";
    public const string ScrumMaster = "SCRUM_MASTER";
    public const string Admin = "ADMIN";

    public static readonly string[] All = { Member, ScrumMaster, Admin };
}

public class AppUser : IdentityUser<Guid>
{
    public string FullName { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<Membership> Memberships { get; set; } = new();
}

public class Team
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<Membership> Memberships { get; set; } = new();
    public List<Sprint> Sprints { get; set; } = new();
}

public class Membership
{
    public Guid UserId { get; set; }
    public AppUser? User { get; set; }
    public Guid TeamId { get; set; }
    public Team? Team { get; set; }
    public DateTime JoinedAt { get; set; } = DateTime.UtcNow;
}

public enum SprintStatus { Draft, Planning, Active, AwaitingResults, Finalized, Revised }

public class Sprint
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TeamId { get; set; }
    public Team? Team { get; set; }
    public string Name { get; set; } = "";
    public DateTime StartAt { get; set; }
    public DateTime EndAt { get; set; }
    public SprintStatus Status { get; set; } = SprintStatus.Draft;
    public bool IsAtypical { get; set; }
    public DateTime? LockedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<Question> Questions { get; set; } = new();
}

public enum TaskCategory { Frontend, Backend, Bug, Testare, Altele, DevOps }
public enum QuestionStatus { Active, Cancelled, Deleted }

/// <summary>O întrebare = o sarcină din sprint care se estimează.</summary>
public class Question
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SprintId { get; set; }
    public Sprint? Sprint { get; set; }
    public Guid AssigneeId { get; set; }
    public AppUser? Assignee { get; set; }
    public string Title { get; set; } = "";
    public TaskCategory Category { get; set; }
    public string DoneCriteria { get; set; } = "";
    public QuestionStatus Status { get; set; } = QuestionStatus.Active;
    public string? CancelReason { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<Prediction> Predictions { get; set; } = new();
    public Outcome? Outcome { get; set; }
}

/// <summary>Estimarea unui membru (0–100%) pentru o întrebare.</summary>
public class Prediction
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid QuestionId { get; set; }
    public Question? Question { get; set; }
    public Guid UserId { get; set; }
    public AppUser? User { get; set; }
    public int Probability { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LockedAt { get; set; }
    public int Version { get; set; } = 1;
}

public class Outcome
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid QuestionId { get; set; }
    public Question? Question { get; set; }
    public bool Accepted { get; set; }
    public Guid ConfirmerId { get; set; }
    public AppUser? Confirmer { get; set; }
    public string? Reason { get; set; }
    public int Revision { get; set; } = 1;
    public DateTime ConfirmedAt { get; set; } = DateTime.UtcNow;
}

public enum AppealStatus { Pending, Admitted, Rejected }

public class Appeal
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OutcomeId { get; set; }
    public Outcome? Outcome { get; set; }
    /// <summary>Versiunea rezultatului la momentul contestației.</summary>
    public int OutcomeRevision { get; set; } = 1;
    public Guid AuthorId { get; set; }
    public AppUser? Author { get; set; }
    public string Reason { get; set; } = "";
    public AppealStatus Status { get; set; } = AppealStatus.Pending;
    public Guid? ReviewerId { get; set; }
    public AppUser? Reviewer { get; set; }
    public string? ReviewReason { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ReviewedAt { get; set; }
}

/// <summary>Puncte acordate pentru o estimare; unic pe (estimare, versiunea rezultatului).</summary>
public class RewardEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PredictionId { get; set; }
    public Prediction? Prediction { get; set; }
    public int OutcomeRevision { get; set; }
    public decimal Brier { get; set; }
    public decimal Points { get; set; }
    public string Reason { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class Badge
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Rule { get; set; } = "";
}

public class UserBadge
{
    public Guid UserId { get; set; }
    public AppUser? User { get; set; }
    public Guid BadgeId { get; set; }
    public Badge? Badge { get; set; }
    public DateTime EarnedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Jurnal de audit: se adaugă rânduri, nu se modifică.</summary>
public class AuditEvent
{
    public long Id { get; set; }
    public Guid? ActorId { get; set; }
    public string ObjectType { get; set; } = "";
    public string ObjectId { get; set; } = "";
    public string Action { get; set; } = "";
    public string? BeforeJson { get; set; }
    public string? AfterJson { get; set; }
    public DateTime OccurredAt { get; set; } = DateTime.UtcNow;
}
