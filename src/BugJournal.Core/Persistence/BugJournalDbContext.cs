using BugJournal.Core.Modules.BugJournal.Domain;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace BugJournal.Core.Persistence;

public sealed class BugJournalDbContext(DbContextOptions<BugJournalDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<BugCategory> BugCategories => Set<BugCategory>();
    public DbSet<BugEntry> BugEntries => Set<BugEntry>();
    public DbSet<BugEntrySecondaryCategory> BugEntrySecondaryCategories => Set<BugEntrySecondaryCategory>();
    public DbSet<BugEntryTag> BugEntryTags => Set<BugEntryTag>();
    public DbSet<BugEntryRelation> BugEntryRelations => Set<BugEntryRelation>();
    public DbSet<BugPattern> BugPatterns => Set<BugPattern>();
    public DbSet<BugPatternEntry> BugPatternEntries => Set<BugPatternEntry>();
    public DbSet<PreventionStrategy> PreventionStrategies => Set<PreventionStrategy>();
    public DbSet<PreventionStrategyBug> PreventionStrategyBugs => Set<PreventionStrategyBug>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<BugCategory>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.GroupName).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(1000);
            entity.HasIndex(x => new { x.GroupName, x.Name }).IsUnique();
        });

        builder.Entity<BugEntry>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.BugCode).HasMaxLength(32).IsRequired();
            entity.Property(x => x.Title).HasMaxLength(240).IsRequired();
            entity.Property(x => x.ApplicationName).HasMaxLength(160).IsRequired();
            entity.Property(x => x.ProductionEnvironment).HasMaxLength(120);
            entity.Property(x => x.ApplicationVersion).HasMaxLength(80);
            entity.Property(x => x.RelatedIssueUrl).HasMaxLength(500);
            entity.Property(x => x.RelatedRepository).HasMaxLength(300);
            entity.Property(x => x.RelatedPullRequest).HasMaxLength(300);
            entity.Property(x => x.RelatedFileOrComponent).HasMaxLength(400);
            entity.Property(x => x.ProgrammingLanguage).HasMaxLength(80);
            entity.Property(x => x.TechnologyFramework).HasMaxLength(160);
            entity.Property(x => x.ArchitecturalLayer).HasMaxLength(120);
            entity.Property(x => x.OriginatedPhase).HasMaxLength(120);
            entity.Property(x => x.DetectionShouldHaveOccurredPhase).HasMaxLength(120);
            entity.Property(x => x.AiToolUsed).HasMaxLength(120);
            entity.Property(x => x.AiModelUsed).HasMaxLength(120);
            entity.Property(x => x.AgentResponsible).HasMaxLength(120);
            entity.Property(x => x.DevelopmentWorkflow).HasMaxLength(160);
            entity.Property(x => x.CreatedByUserId).HasMaxLength(128);

            entity.HasIndex(x => x.BugCode).IsUnique();
            entity.HasIndex(x => x.ApplicationName);
            entity.HasIndex(x => x.Severity);
            entity.HasIndex(x => x.Status);
            entity.HasIndex(x => x.DateDiscoveredUtc);
            entity.HasIndex(x => x.DateRecordedUtc);
            entity.HasIndex(x => x.PrimaryCategoryId);
            entity.HasIndex(x => x.ArchitecturalLayer);
            entity.HasIndex(x => x.DevelopmentSource);
            entity.HasIndex(x => x.RootCauseConfidence);

            entity.HasOne(x => x.PrimaryCategory)
                .WithMany(c => c.PrimaryBugEntries)
                .HasForeignKey(x => x.PrimaryCategoryId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<BugEntrySecondaryCategory>(entity =>
        {
            entity.HasKey(x => new { x.BugEntryId, x.BugCategoryId });
            entity.HasOne(x => x.BugEntry)
                .WithMany(b => b.SecondaryCategories)
                .HasForeignKey(x => x.BugEntryId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.BugCategory)
                .WithMany(c => c.SecondaryBugLinks)
                .HasForeignKey(x => x.BugCategoryId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<BugEntryTag>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Tag).HasMaxLength(80).IsRequired();
            entity.Property(x => x.NormalizedTag).HasMaxLength(80).IsRequired();
            entity.HasIndex(x => new { x.BugEntryId, x.NormalizedTag }).IsUnique();
            entity.HasIndex(x => x.NormalizedTag);
            entity.HasOne(x => x.BugEntry)
                .WithMany(b => b.Tags)
                .HasForeignKey(x => x.BugEntryId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<BugEntryRelation>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.RelationType).HasMaxLength(60).IsRequired();
            entity.HasIndex(x => new { x.SourceBugEntryId, x.TargetBugEntryId }).IsUnique();
            entity.HasOne(x => x.SourceBugEntry)
                .WithMany(b => b.OutgoingRelations)
                .HasForeignKey(x => x.SourceBugEntryId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.TargetBugEntry)
                .WithMany(b => b.IncomingRelations)
                .HasForeignKey(x => x.TargetBugEntryId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<BugPattern>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.FingerprintKey).HasMaxLength(240).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(240).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(2000).IsRequired();
            entity.Property(x => x.AffectedApplications).HasMaxLength(1000);
            entity.Property(x => x.SeverityDistributionJson).HasMaxLength(1000);
            entity.Property(x => x.RecommendedPreventionSummary).HasMaxLength(2000);
            entity.Property(x => x.ReviewNotes).HasMaxLength(2000);

            entity.HasIndex(x => x.FingerprintKey).IsUnique();
            entity.HasIndex(x => x.ReviewStatus);
            entity.HasIndex(x => x.PatternType);

            entity.HasOne(x => x.MergedIntoPattern)
                .WithMany()
                .HasForeignKey(x => x.MergedIntoPatternId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<BugPatternEntry>(entity =>
        {
            entity.HasKey(x => new { x.BugPatternId, x.BugEntryId });
            entity.HasOne(x => x.BugPattern)
                .WithMany(p => p.Entries)
                .HasForeignKey(x => x.BugPatternId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.BugEntry)
                .WithMany(b => b.PatternLinks)
                .HasForeignKey(x => x.BugEntryId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<PreventionStrategy>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Title).HasMaxLength(240).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(2000);
            entity.Property(x => x.RecommendedAction).HasMaxLength(3000).IsRequired();
            entity.Property(x => x.TargetApplicationOrTechnology).HasMaxLength(200);
            entity.Property(x => x.VerificationMethod).HasMaxLength(1000);
            entity.Property(x => x.ImplementationEvidence).HasMaxLength(2000);

            entity.HasIndex(x => x.Status);
            entity.HasIndex(x => x.Priority);
            entity.HasIndex(x => x.StrategyType);

            entity.HasOne(x => x.RelatedPattern)
                .WithMany(p => p.PreventionStrategies)
                .HasForeignKey(x => x.RelatedPatternId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(x => x.TargetCategory)
                .WithMany()
                .HasForeignKey(x => x.TargetCategoryId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<PreventionStrategyBug>(entity =>
        {
            entity.HasKey(x => new { x.PreventionStrategyId, x.BugEntryId });
            entity.HasOne(x => x.PreventionStrategy)
                .WithMany(s => s.SupportingBugs)
                .HasForeignKey(x => x.PreventionStrategyId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.BugEntry)
                .WithMany(b => b.PreventionLinks)
                .HasForeignKey(x => x.BugEntryId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
