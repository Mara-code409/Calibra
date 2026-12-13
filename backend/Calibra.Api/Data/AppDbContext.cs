using Calibra.Api.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Calibra.Api.Data;

public class AppDbContext : IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Team> Teams => Set<Team>();
    public DbSet<Membership> Memberships => Set<Membership>();
    public DbSet<Sprint> Sprints => Set<Sprint>();
    public DbSet<Question> Questions => Set<Question>();
    public DbSet<Prediction> Predictions => Set<Prediction>();
    public DbSet<Outcome> Outcomes => Set<Outcome>();
    public DbSet<Appeal> Appeals => Set<Appeal>();
    public DbSet<RewardEvent> RewardEvents => Set<RewardEvent>();
    public DbSet<Badge> Badges => Set<Badge>();
    public DbSet<UserBadge> UserBadges => Set<UserBadge>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        b.Entity<AppUser>(e =>
        {
            e.Property(u => u.FullName).HasMaxLength(120).IsRequired();
            e.HasIndex(u => u.NormalizedEmail).IsUnique();
        });

        b.Entity<Team>(e =>
        {
            e.Property(t => t.Name).HasMaxLength(80).IsRequired();
            e.HasIndex(t => t.Name).IsUnique();
        });

        b.Entity<Membership>(e =>
        {
            e.HasKey(m => new { m.UserId, m.TeamId });
            e.HasOne(m => m.User).WithMany(u => u.Memberships).HasForeignKey(m => m.UserId);
            e.HasOne(m => m.Team).WithMany(t => t.Memberships).HasForeignKey(m => m.TeamId);
        });

        b.Entity<Sprint>(e =>
        {
            e.Property(s => s.Name).HasMaxLength(80).IsRequired();
            e.Property(s => s.Status).HasConversion<string>().HasMaxLength(20);
            e.HasOne(s => s.Team).WithMany(t => t.Sprints).HasForeignKey(s => s.TeamId);
            e.HasIndex(s => new { s.TeamId, s.StartAt });
            e.ToTable(t => t.HasCheckConstraint("ck_sprint_interval", "\"EndAt\" > \"StartAt\""));
        });

        b.Entity<Question>(e =>
        {
            e.Property(q => q.Title).HasMaxLength(200).IsRequired();
            e.Property(q => q.DoneCriteria).IsRequired();
            e.Property(q => q.Category).HasConversion<string>().HasMaxLength(20);
            e.Property(q => q.Status).HasConversion<string>().HasMaxLength(20);
            e.HasOne(q => q.Sprint).WithMany(s => s.Questions).HasForeignKey(q => q.SprintId);
            e.HasOne(q => q.Assignee).WithMany().HasForeignKey(q => q.AssigneeId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(q => new { q.SprintId, q.Category });
        });

        b.Entity<Prediction>(e =>
        {
            e.HasOne(p => p.Question).WithMany(q => q.Predictions).HasForeignKey(p => p.QuestionId);
            e.HasOne(p => p.User).WithMany().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(p => new { p.QuestionId, p.UserId }).IsUnique();
            e.HasIndex(p => new { p.UserId, p.QuestionId });
            e.Property(p => p.Version).IsConcurrencyToken();
            e.ToTable(t => t.HasCheckConstraint("ck_prediction_probability", "\"Probability\" BETWEEN 0 AND 100"));
        });

        b.Entity<Outcome>(e =>
        {
            e.HasOne(o => o.Question).WithOne(q => q.Outcome).HasForeignKey<Outcome>(o => o.QuestionId);
            e.HasIndex(o => o.QuestionId).IsUnique();
            e.HasOne(o => o.Confirmer).WithMany().HasForeignKey(o => o.ConfirmerId).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t => t.HasCheckConstraint("ck_outcome_revision", "\"Revision\" >= 1"));
        });

        b.Entity<Appeal>(e =>
        {
            e.Property(a => a.Reason).IsRequired();
            e.Property(a => a.Status).HasConversion<string>().HasMaxLength(20);
            e.HasOne(a => a.Outcome).WithMany().HasForeignKey(a => a.OutcomeId);
            e.HasOne(a => a.Author).WithMany().HasForeignKey(a => a.AuthorId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(a => a.Reviewer).WithMany().HasForeignKey(a => a.ReviewerId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(a => new { a.Status, a.CreatedAt });
            // Un membru poate contesta o singură dată fiecare versiune a unui rezultat.
            e.HasIndex(a => new { a.OutcomeId, a.AuthorId, a.OutcomeRevision }).IsUnique();
            e.ToTable(t => t.HasCheckConstraint("ck_appeal_revision", "\"OutcomeRevision\" >= 1"));
        });

        b.Entity<RewardEvent>(e =>
        {
            e.Property(r => r.Brier).HasPrecision(6, 4);
            e.Property(r => r.Points).HasPrecision(6, 2);
            e.HasOne(r => r.Prediction).WithMany().HasForeignKey(r => r.PredictionId);
            e.HasIndex(r => new { r.PredictionId, r.OutcomeRevision }).IsUnique();
            e.ToTable(t =>
            {
                t.HasCheckConstraint("ck_reward_brier", "\"Brier\" BETWEEN 0 AND 1");
                t.HasCheckConstraint("ck_reward_revision", "\"OutcomeRevision\" >= 1");
            });
        });

        b.Entity<Badge>(e =>
        {
            e.HasIndex(x => x.Code).IsUnique();
        });

        b.Entity<UserBadge>(e =>
        {
            e.HasKey(ub => new { ub.UserId, ub.BadgeId });
            e.HasOne(ub => ub.User).WithMany().HasForeignKey(ub => ub.UserId);
            e.HasOne(ub => ub.Badge).WithMany().HasForeignKey(ub => ub.BadgeId);
        });

        b.Entity<AuditEvent>(e =>
        {
            e.Property(a => a.ObjectType).HasMaxLength(40);
            e.Property(a => a.Action).HasMaxLength(60);
            e.HasIndex(a => new { a.ObjectType, a.ObjectId });
        });
    }
}
