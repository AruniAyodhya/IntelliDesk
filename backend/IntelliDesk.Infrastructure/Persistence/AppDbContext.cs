using IntelliDesk.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace IntelliDesk.Infrastructure.Persistence;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<TicketStatus> TicketStatuses => Set<TicketStatus>();
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<TicketComment> TicketComments => Set<TicketComment>();
    public DbSet<Attachment> Attachments => Set<Attachment>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<TicketHistory> TicketHistories => Set<TicketHistory>();
    public DbSet<KnowledgeArticle> KnowledgeArticles => Set<KnowledgeArticle>();
    public DbSet<AiAnalysis> AiAnalyses => Set<AiAnalysis>();
    public DbSet<AiAnalysisSource> AiAnalysisSources => Set<AiAnalysisSource>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<AgentSettings> AgentSettings => Set<AgentSettings>();
    public DbSet<AgentActionProposal> AgentActionProposals => Set<AgentActionProposal>();
    public DbSet<AgentRun> AgentRuns => Set<AgentRun>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // 1. ROLES
        modelBuilder.Entity<Role>(e =>
        {
            e.ToTable("ROLES");
            e.HasKey(x => x.RoleId);
            e.Property(x => x.RoleName).HasMaxLength(30).IsRequired();
            e.HasIndex(x => x.RoleName).IsUnique();
            e.Property(x => x.Description).HasMaxLength(200);
        });

        // 2. DEPARTMENTS
        modelBuilder.Entity<Department>(e =>
        {
            e.ToTable("DEPARTMENTS");
            e.HasKey(x => x.DepartmentId);
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.HasIndex(x => x.Name).IsUnique();
            e.Property(x => x.SupportEmail).HasMaxLength(254);
        });

        // 3. USERS
        modelBuilder.Entity<User>(e =>
        {
            e.ToTable("USERS");
            e.HasKey(x => x.UserId);
            e.Property(x => x.EmployeeNo).HasMaxLength(30).IsRequired();
            e.HasIndex(x => x.EmployeeNo).IsUnique();
            e.Property(x => x.FullName).HasMaxLength(150).IsRequired();
            e.Property(x => x.Email).HasMaxLength(254).IsRequired();
            e.HasIndex(x => x.Email).IsUnique();
            e.Property(x => x.PasswordHash).HasMaxLength(255).IsRequired();
            e.Property(x => x.ProfilePictureUrl).HasMaxLength(500);

            e.HasOne(x => x.Role).WithMany(r => r.Users).HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Department).WithMany(d => d.Users).HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
        });

        // 4. CATEGORIES
        modelBuilder.Entity<Category>(e =>
        {
            e.ToTable("CATEGORIES");
            e.HasKey(x => x.CategoryId);
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.HasIndex(x => x.Name).IsUnique();
            e.HasOne(x => x.DefaultDepartment).WithMany(d => d.Categories).HasForeignKey(x => x.DefaultDepartmentId).OnDelete(DeleteBehavior.Restrict);
        });

        // 5. TICKET_STATUS
        modelBuilder.Entity<TicketStatus>(e =>
        {
            e.ToTable("TICKET_STATUS");
            e.HasKey(x => x.StatusId);
            e.Property(x => x.StatusName).HasMaxLength(30).IsRequired();
            e.HasIndex(x => x.StatusName).IsUnique();
        });

        // 6. TICKETS
        modelBuilder.Entity<Ticket>(e =>
        {
            e.ToTable("TICKETS");
            e.HasKey(x => x.TicketId);
            e.Property(x => x.TicketRef).HasMaxLength(20).IsRequired();
            e.HasIndex(x => x.TicketRef).IsUnique();
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.Priority).HasMaxLength(10).IsRequired();
            e.Property(x => x.Impact).HasMaxLength(10).IsRequired();

            e.HasOne(x => x.Requester).WithMany().HasForeignKey(x => x.RequesterId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Assignee).WithMany().HasForeignKey(x => x.AssignedTo).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Status).WithMany().HasForeignKey(x => x.StatusId).OnDelete(DeleteBehavior.Restrict);

            e.HasIndex(x => new { x.StatusId, x.Priority, x.CreatedAt });
            e.HasIndex(x => new { x.AssignedTo, x.StatusId });
        });

        // 7. TICKET_COMMENTS
        modelBuilder.Entity<TicketComment>(e =>
        {
            e.ToTable("TICKET_COMMENTS");
            e.HasKey(x => x.CommentId);
            e.HasOne(x => x.Ticket).WithMany(t => t.Comments).HasForeignKey(x => x.TicketId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Author).WithMany().HasForeignKey(x => x.AuthorId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.TicketId, x.CreatedAt });
        });

        // 8. ATTACHMENTS
        modelBuilder.Entity<Attachment>(e =>
        {
            e.ToTable("ATTACHMENTS");
            e.HasKey(x => x.AttachmentId);
            e.Property(x => x.FileName).HasMaxLength(255).IsRequired();
            e.Property(x => x.StorageKey).HasMaxLength(500).IsRequired();
            e.Property(x => x.MimeType).HasMaxLength(100).IsRequired();
            e.HasOne(x => x.Ticket).WithMany(t => t.Attachments).HasForeignKey(x => x.TicketId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Uploader).WithMany().HasForeignKey(x => x.UploadedBy).OnDelete(DeleteBehavior.Restrict);
        });

        // 9. NOTIFICATIONS
        modelBuilder.Entity<Notification>(e =>
        {
            e.ToTable("NOTIFICATIONS");
            e.HasKey(x => x.NotificationId);
            e.Property(x => x.Type).HasMaxLength(40).IsRequired();
            e.Property(x => x.Message).HasMaxLength(500).IsRequired();
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Ticket).WithMany().HasForeignKey(x => x.TicketId).OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(x => new { x.UserId, x.IsRead, x.CreatedAt });
        });

        // 10. TICKET_HISTORY
        modelBuilder.Entity<TicketHistory>(e =>
        {
            e.ToTable("TICKET_HISTORY");
            e.HasKey(x => x.HistoryId);
            e.Property(x => x.FieldName).HasMaxLength(50).IsRequired();
            e.Property(x => x.OldValue).HasMaxLength(4000);
            e.Property(x => x.NewValue).HasMaxLength(4000);
            e.HasOne(x => x.Ticket).WithMany(t => t.History).HasForeignKey(x => x.TicketId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Actor).WithMany().HasForeignKey(x => x.ChangedBy).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.TicketId, x.ChangedAt });
        });

        // 11. KNOWLEDGE_ARTICLES
        modelBuilder.Entity<KnowledgeArticle>(e =>
        {
            e.ToTable("KNOWLEDGE_ARTICLES");
            e.HasKey(x => x.ArticleId);
            e.Property(x => x.Title).HasMaxLength(250).IsRequired();
            e.Property(x => x.Status).HasMaxLength(20).IsRequired();
            e.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Author).WithMany().HasForeignKey(x => x.AuthorId).OnDelete(DeleteBehavior.Restrict);
        });

        // 12. AI_ANALYSES
        modelBuilder.Entity<AiAnalysis>(e =>
        {
            e.ToTable("AI_ANALYSES");
            e.HasKey(x => x.AnalysisId);
            e.Property(x => x.ModelVersion).HasMaxLength(80).IsRequired();
            e.Property(x => x.PredictedPriority).HasMaxLength(10);
            e.Property(x => x.Confidence).HasPrecision(5, 4);
            e.Property(x => x.MaxSimilarity).HasPrecision(5, 4);
            e.Property(x => x.StrippedCitationsJson).HasMaxLength(2000);
            e.Property(x => x.CitedArticlesJson).HasColumnType("NCLOB");
            e.Property(x => x.ReviewStatus).HasMaxLength(20).IsRequired();

            e.HasOne(x => x.Ticket).WithMany(t => t.AiAnalyses).HasForeignKey(x => x.TicketId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.PredictedCategory).WithMany().HasForeignKey(x => x.PredictedCategoryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.RecommendedDepartment).WithMany().HasForeignKey(x => x.RecommendedDepartmentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Reviewer).WithMany().HasForeignKey(x => x.ReviewedBy).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.TicketId);
        });

        // 13. AI_ANALYSIS_SOURCES (Composite PK)
        modelBuilder.Entity<AiAnalysisSource>(e =>
        {
            e.ToTable("AI_ANALYSIS_SOURCES");
            e.HasKey(x => new { x.AnalysisId, x.ArticleId });
            e.Property(x => x.SimilarityScore).HasPrecision(6, 5);
            e.HasOne(x => x.Analysis).WithMany(a => a.Sources).HasForeignKey(x => x.AnalysisId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Article).WithMany().HasForeignKey(x => x.ArticleId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.ArticleId);
        });

        // 14. AUDIT_LOGS
        modelBuilder.Entity<AuditLog>(e =>
        {
            e.ToTable("AUDIT_LOGS");
            e.HasKey(x => x.AuditId);
            e.Property(x => x.Action).HasMaxLength(80).IsRequired();
            e.Property(x => x.EntityType).HasMaxLength(50).IsRequired();
            e.Property(x => x.EntityId).HasMaxLength(50).IsRequired();
            e.Property(x => x.IpAddress).HasMaxLength(45);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.EntityType, x.EntityId, x.CreatedAt });
        });

        // 15. AGENT_SETTINGS (singleton row Id = 1)
        modelBuilder.Entity<AgentSettings>(e =>
        {
            e.ToTable("AGENT_SETTINGS");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Mode).HasMaxLength(30).IsRequired();
            e.Property(x => x.MinAutoExecuteConfidence).HasPrecision(5, 4);
            e.Property(x => x.MinAutoExecuteSimilarity).HasPrecision(5, 4);
            e.HasOne(x => x.UpdatedByUser).WithMany().HasForeignKey(x => x.UpdatedByUserId).OnDelete(DeleteBehavior.SetNull);
        });

        // 16. AGENT_ACTION_PROPOSALS
        modelBuilder.Entity<AgentActionProposal>(e =>
        {
            e.ToTable("AGENT_ACTION_PROPOSALS");
            e.HasKey(x => x.Id);
            e.Property(x => x.RunId).HasMaxLength(64).IsRequired();
            e.Property(x => x.IdempotencyKey).HasMaxLength(160).IsRequired();
            e.HasIndex(x => x.IdempotencyKey).IsUnique();
            e.Property(x => x.ActionType).HasMaxLength(50).IsRequired();
            e.Property(x => x.Status).HasMaxLength(30).IsRequired();
            e.Property(x => x.PayloadJson).HasColumnType("NCLOB").IsRequired();
            e.Property(x => x.PreviousStateJson).HasColumnType("NCLOB");
            e.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
            e.Property(x => x.CalibratedConfidence).HasPrecision(5, 4);
            e.Property(x => x.MaxSimilarity).HasPrecision(5, 4);
            e.HasOne(x => x.Ticket).WithMany().HasForeignKey(x => x.TicketId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.DecidedByUser).WithMany().HasForeignKey(x => x.DecidedByUserId).OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(x => new { x.TicketId, x.CreatedAt });
            e.HasIndex(x => x.RunId);
        });

        // 17. AGENT_RUNS (no strict FK from AGENT_ACTION_PROPOSALS.RunId so legacy rows remain valid)
        modelBuilder.Entity<AgentRun>(e =>
        {
            e.ToTable("AGENT_RUNS");
            e.HasKey(x => x.Id);
            e.Property(x => x.RunId).HasMaxLength(64).IsRequired();
            e.HasIndex(x => x.RunId).IsUnique();
            e.Property(x => x.AutonomyMode).HasMaxLength(30).IsRequired();
            e.Property(x => x.RouteSelected).HasMaxLength(50);
            e.Property(x => x.RouteConfidence).HasPrecision(5, 4);
            e.Property(x => x.RecommendedQueue).HasMaxLength(100);
            e.Property(x => x.SuggestedSlaTier).HasMaxLength(50);
            e.Property(x => x.StopReason).HasMaxLength(50);
            e.Property(x => x.EvaluatorStatus).HasMaxLength(30);
            e.Property(x => x.EvaluatorScore).HasPrecision(5, 4);
            e.Property(x => x.MaxSimilarity).HasPrecision(5, 4);
            e.Property(x => x.CalibratedConfidence).HasPrecision(5, 4);
            e.Property(x => x.PreflightMs).HasPrecision(10, 2);
            e.Property(x => x.AgentLoopMs).HasPrecision(10, 2);
            e.Property(x => x.EvaluatorLatencyMs).HasPrecision(10, 2);
            e.Property(x => x.TotalLatencyMs).HasPrecision(10, 2);
            e.Property(x => x.Outcome).HasMaxLength(40).IsRequired();
            e.Property(x => x.SafetyFlagsJson).HasColumnType("NCLOB");
            e.Property(x => x.TraceStepsJson).HasColumnType("NCLOB");
            e.Property(x => x.ToolCallsJson).HasColumnType("NCLOB");
            e.Property(x => x.EvaluatorVerdictJson).HasColumnType("NCLOB");
            e.Property(x => x.AutoActionsTakenJson).HasColumnType("NCLOB");
            e.HasOne(x => x.Ticket).WithMany().HasForeignKey(x => x.TicketId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.AiAnalysis).WithMany().HasForeignKey(x => x.AiAnalysisId).OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(x => new { x.TicketId, x.CreatedAt });
        });
    }
}