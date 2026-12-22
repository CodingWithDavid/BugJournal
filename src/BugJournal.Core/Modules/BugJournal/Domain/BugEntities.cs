using Microsoft.AspNetCore.Identity;

namespace BugJournal.Core.Modules.BugJournal.Domain;

public sealed class ApplicationUser : IdentityUser
{
    public string DisplayName { get; set; } = string.Empty;
}

public sealed class BugCategory
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string GroupName { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool IsSeeded { get; set; }
    public bool IsActive { get; set; } = true;
    public int DisplayOrder { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public ICollection<BugEntry> PrimaryBugEntries { get; set; } = new List<BugEntry>();
    public ICollection<BugEntrySecondaryCategory> SecondaryBugLinks { get; set; } = new List<BugEntrySecondaryCategory>();
}

public sealed class BugEntry
{
    // General Information
    public Guid Id { get; set; } = Guid.NewGuid();
    public string BugCode { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string ApplicationName { get; set; } = string.Empty;
    public string? ProductionEnvironment { get; set; }
    public DateTime DateDiscoveredUtc { get; set; } = DateTime.UtcNow;
    public DateTime DateRecordedUtc { get; set; } = DateTime.UtcNow;
    public DateTime? DateResolvedUtc { get; set; }
    public BugSeverity Severity { get; set; } = BugSeverity.Medium;
    public BugStatus Status { get; set; } = BugStatus.Captured;
    public string? ApplicationVersion { get; set; }
    public string? RelatedIssueUrl { get; set; }
    public string? RelatedRepository { get; set; }
    public string? RelatedPullRequest { get; set; }
    public string? RelatedFileOrComponent { get; set; }

    // Technical Information
    public string? ProgrammingLanguage { get; set; }
    public string? TechnologyFramework { get; set; }
    public string? ArchitecturalLayer { get; set; }
    public string? ErrorMessage { get; set; }
    public string? StackTrace { get; set; }
    public string? ExpectedBehavior { get; set; }
    public string? ActualBehavior { get; set; }
    public string? StepsToReproduce { get; set; }
    public string? CodeSnippetBefore { get; set; }
    public string? CodeSnippetAfter { get; set; }

    // Root Cause Analysis
    public Guid? PrimaryCategoryId { get; set; }
    public BugCategory? PrimaryCategory { get; set; }
    public string? TechnicalRootCause { get; set; }
    public string? ContributingFactors { get; set; }
    public string? WhyIntroduced { get; set; }
    public string? WhyNotDetected { get; set; }
    public string? OriginatedPhase { get; set; }
    public string? DetectionShouldHaveOccurredPhase { get; set; }
    public RootCauseConfidence RootCauseConfidence { get; set; } = RootCauseConfidence.Suspected;
    public bool IsAiClassified { get; set; }

    // Development Context
    public DevelopmentSource DevelopmentSource { get; set; } = DevelopmentSource.Unknown;
    public string? AiToolUsed { get; set; }
    public string? AiModelUsed { get; set; }
    public string? AgentResponsible { get; set; }
    public string? DevelopmentWorkflow { get; set; }
    public bool? HadAcceptanceCriteria { get; set; }
    public bool? HadAutomatedTests { get; set; }
    public bool? HadCodeReview { get; set; }
    public FunctionalityScope FunctionalityScope { get; set; } = FunctionalityScope.Unknown;

    // Production Impact
    public string? UserImpact { get; set; }
    public string? BusinessImpact { get; set; }
    public int? EstimatedMinutesToDiagnose { get; set; }
    public int? EstimatedMinutesToResolve { get; set; }
    public bool? HotfixRequired { get; set; }

    // Lessons Learned
    public string? WhatILearned { get; set; }
    public string? HowToPrevent { get; set; }
    public string? RecommendedCodingPractice { get; set; }
    public string? RecommendedTestCases { get; set; }
    public string? RecommendedCodeReviewChecks { get; set; }
    public string? RecommendedAiInstructions { get; set; }
    public string? RecommendedAgentOrSkillChanges { get; set; }

    // Audit & Privacy
    public bool ContainsSensitiveDataWarning { get; set; }
    public bool IsReviewed { get; set; }
    public string? CreatedByUserId { get; set; }
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    // Navigation Collections
    public ICollection<BugEntrySecondaryCategory> SecondaryCategories { get; set; } = new List<BugEntrySecondaryCategory>();
    public ICollection<BugEntryTag> Tags { get; set; } = new List<BugEntryTag>();
    public ICollection<BugEntryRelation> OutgoingRelations { get; set; } = new List<BugEntryRelation>();
    public ICollection<BugEntryRelation> IncomingRelations { get; set; } = new List<BugEntryRelation>();
    public ICollection<BugPatternEntry> PatternLinks { get; set; } = new List<BugPatternEntry>();
    public ICollection<PreventionStrategyBug> PreventionLinks { get; set; } = new List<PreventionStrategyBug>();
}

public sealed class BugEntrySecondaryCategory
{
    public Guid BugEntryId { get; set; }
    public BugEntry BugEntry { get; set; } = null!;
    public Guid BugCategoryId { get; set; }
    public BugCategory BugCategory { get; set; } = null!;
}

public sealed class BugEntryTag
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BugEntryId { get; set; }
    public BugEntry BugEntry { get; set; } = null!;
    public string Tag { get; set; } = string.Empty;
    public string NormalizedTag { get; set; } = string.Empty;
}

public sealed class BugEntryRelation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SourceBugEntryId { get; set; }
    public BugEntry SourceBugEntry { get; set; } = null!;
    public Guid TargetBugEntryId { get; set; }
    public BugEntry TargetBugEntry { get; set; } = null!;
    public string RelationType { get; set; } = "Related";
    public bool IsAiSuggested { get; set; }
}

public sealed class BugPattern
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string FingerprintKey { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public PatternType PatternType { get; set; }
    public PatternEvidenceKind EvidenceKind { get; set; } = PatternEvidenceKind.ObservedCorrelation;
    public PatternReviewStatus ReviewStatus { get; set; } = PatternReviewStatus.Detected;
    public Guid? MergedIntoPatternId { get; set; }
    public BugPattern? MergedIntoPattern { get; set; }
    public bool IsAiGenerated { get; set; }
    public int OccurrenceCount { get; set; }
    public string AffectedApplications { get; set; } = string.Empty;
    public string SeverityDistributionJson { get; set; } = "{}";
    public DateTime FirstOccurrenceUtc { get; set; }
    public DateTime MostRecentOccurrenceUtc { get; set; }
    public string RecommendedPreventionSummary { get; set; } = string.Empty;
    public string? ReviewNotes { get; set; }
    public DateTime LastAnalyzedUtc { get; set; } = DateTime.UtcNow;

    public ICollection<BugPatternEntry> Entries { get; set; } = new List<BugPatternEntry>();
    public ICollection<PreventionStrategy> PreventionStrategies { get; set; } = new List<PreventionStrategy>();
}

public sealed class BugPatternEntry
{
    public Guid BugPatternId { get; set; }
    public BugPattern BugPattern { get; set; } = null!;
    public Guid BugEntryId { get; set; }
    public BugEntry BugEntry { get; set; } = null!;
}

public sealed class PreventionStrategy
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public PreventionStrategyType StrategyType { get; set; }
    public Guid? RelatedPatternId { get; set; }
    public BugPattern? RelatedPattern { get; set; }
    public string RecommendedAction { get; set; } = string.Empty;
    public string? TargetApplicationOrTechnology { get; set; }
    public Guid? TargetCategoryId { get; set; }
    public BugCategory? TargetCategory { get; set; }
    public PreventionPriority Priority { get; set; } = PreventionPriority.Medium;
    public PreventionStatus Status { get; set; } = PreventionStatus.Proposed;
    public DateTime DateCreatedUtc { get; set; } = DateTime.UtcNow;
    public DateTime? DateImplementedUtc { get; set; }
    public string? VerificationMethod { get; set; }
    public string? ImplementationEvidence { get; set; }
    public bool IsAiSuggested { get; set; }
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    public ICollection<PreventionStrategyBug> SupportingBugs { get; set; } = new List<PreventionStrategyBug>();
}

public sealed class PreventionStrategyBug
{
    public Guid PreventionStrategyId { get; set; }
    public PreventionStrategy PreventionStrategy { get; set; } = null!;
    public Guid BugEntryId { get; set; }
    public BugEntry BugEntry { get; set; } = null!;
}
