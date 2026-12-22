using System.ComponentModel.DataAnnotations;
using BugJournal.Core.Common.Security;
using BugJournal.Core.Modules.BugJournal.Domain;

namespace BugJournal.Core.Modules.BugJournal.Features.Bugs;

public sealed record BugCategoryRefDto(Guid Id, string GroupName, string Name);

public sealed record RelatedBugRefDto(Guid Id, string BugCode, string Title, BugSeverity Severity, string RelationType, bool IsAiSuggested);

public sealed record BugSummaryDto(
    Guid Id,
    string BugCode,
    string Title,
    string ApplicationName,
    string? TechnologyFramework,
    string? ArchitecturalLayer,
    BugSeverity Severity,
    BugStatus Status,
    DateTime DateDiscoveredUtc,
    DateTime DateRecordedUtc,
    DateTime? DateResolvedUtc,
    Guid? PrimaryCategoryId,
    string? PrimaryCategoryName,
    string? PrimaryCategoryGroup,
    RootCauseConfidence RootCauseConfidence,
    DevelopmentSource DevelopmentSource,
    string? AiModelUsed,
    string? AgentResponsible,
    string? OriginatedPhase,
    bool IsReviewed,
    bool ContainsSensitiveDataWarning,
    IReadOnlyList<string> Tags);

public sealed record BugDetailDto(
    Guid Id,
    string BugCode,
    string Title,
    string? Description,
    string ApplicationName,
    string? ProductionEnvironment,
    DateTime DateDiscoveredUtc,
    DateTime DateRecordedUtc,
    DateTime? DateResolvedUtc,
    BugSeverity Severity,
    BugStatus Status,
    string? ApplicationVersion,
    string? RelatedIssueUrl,
    string? RelatedRepository,
    string? RelatedPullRequest,
    string? RelatedFileOrComponent,
    string? ProgrammingLanguage,
    string? TechnologyFramework,
    string? ArchitecturalLayer,
    string? ErrorMessage,
    string? StackTrace,
    string? ExpectedBehavior,
    string? ActualBehavior,
    string? StepsToReproduce,
    string? CodeSnippetBefore,
    string? CodeSnippetAfter,
    BugCategoryRefDto? PrimaryCategory,
    IReadOnlyList<BugCategoryRefDto> SecondaryCategories,
    string? TechnicalRootCause,
    string? ContributingFactors,
    string? WhyIntroduced,
    string? WhyNotDetected,
    string? OriginatedPhase,
    string? DetectionShouldHaveOccurredPhase,
    RootCauseConfidence RootCauseConfidence,
    bool IsAiClassified,
    DevelopmentSource DevelopmentSource,
    string? AiToolUsed,
    string? AiModelUsed,
    string? AgentResponsible,
    string? DevelopmentWorkflow,
    bool? HadAcceptanceCriteria,
    bool? HadAutomatedTests,
    bool? HadCodeReview,
    FunctionalityScope FunctionalityScope,
    string? UserImpact,
    string? BusinessImpact,
    int? EstimatedMinutesToDiagnose,
    int? EstimatedMinutesToResolve,
    bool? HotfixRequired,
    string? WhatILearned,
    string? HowToPrevent,
    string? RecommendedCodingPractice,
    string? RecommendedTestCases,
    string? RecommendedCodeReviewChecks,
    string? RecommendedAiInstructions,
    string? RecommendedAgentOrSkillChanges,
    IReadOnlyList<string> Tags,
    IReadOnlyList<RelatedBugRefDto> RelatedBugs,
    bool ContainsSensitiveDataWarning,
    bool IsReviewed,
    DateTime UpdatedAtUtc);

public sealed class BugUpsertRequest
{
    [Required(ErrorMessage = "Bug title is required.")]
    [StringLength(240, ErrorMessage = "Title must be 240 characters or fewer.")]
    public string Title { get; set; } = string.Empty;

    [StringLength(8000)]
    public string? Description { get; set; }

    [Required(ErrorMessage = "Application or project name is required.")]
    [StringLength(160, ErrorMessage = "Application name must be 160 characters or fewer.")]
    public string ApplicationName { get; set; } = string.Empty;

    [StringLength(120)]
    public string? ProductionEnvironment { get; set; }

    public DateTime DateDiscoveredUtc { get; set; } = DateTime.UtcNow;
    public DateTime? DateResolvedUtc { get; set; }
    public BugSeverity Severity { get; set; } = BugSeverity.Medium;
    public BugStatus Status { get; set; } = BugStatus.Captured;

    [StringLength(80)]
    public string? ApplicationVersion { get; set; }

    [StringLength(500)]
    public string? RelatedIssueUrl { get; set; }

    [StringLength(300)]
    public string? RelatedRepository { get; set; }

    [StringLength(300)]
    public string? RelatedPullRequest { get; set; }

    [StringLength(400)]
    public string? RelatedFileOrComponent { get; set; }

    [StringLength(80)]
    public string? ProgrammingLanguage { get; set; }

    [StringLength(160)]
    public string? TechnologyFramework { get; set; }

    [StringLength(120)]
    public string? ArchitecturalLayer { get; set; }

    [StringLength(4000)]
    public string? ErrorMessage { get; set; }

    [StringLength(16000)]
    public string? StackTrace { get; set; }

    [StringLength(4000)]
    public string? ExpectedBehavior { get; set; }

    [StringLength(4000)]
    public string? ActualBehavior { get; set; }

    [StringLength(6000)]
    public string? StepsToReproduce { get; set; }

    [StringLength(16000)]
    public string? CodeSnippetBefore { get; set; }

    [StringLength(16000)]
    public string? CodeSnippetAfter { get; set; }

    public Guid? PrimaryCategoryId { get; set; }
    public List<Guid> SecondaryCategoryIds { get; set; } = new();

    [StringLength(4000)]
    public string? TechnicalRootCause { get; set; }

    [StringLength(4000)]
    public string? ContributingFactors { get; set; }

    [StringLength(4000)]
    public string? WhyIntroduced { get; set; }

    [StringLength(4000)]
    public string? WhyNotDetected { get; set; }

    [StringLength(120)]
    public string? OriginatedPhase { get; set; }

    [StringLength(120)]
    public string? DetectionShouldHaveOccurredPhase { get; set; }

    public RootCauseConfidence RootCauseConfidence { get; set; } = RootCauseConfidence.Suspected;
    public bool IsAiClassified { get; set; }

    public DevelopmentSource DevelopmentSource { get; set; } = DevelopmentSource.Unknown;

    [StringLength(120)]
    public string? AiToolUsed { get; set; }

    [StringLength(120)]
    public string? AiModelUsed { get; set; }

    [StringLength(120)]
    public string? AgentResponsible { get; set; }

    [StringLength(160)]
    public string? DevelopmentWorkflow { get; set; }

    public bool? HadAcceptanceCriteria { get; set; }
    public bool? HadAutomatedTests { get; set; }
    public bool? HadCodeReview { get; set; }
    public FunctionalityScope FunctionalityScope { get; set; } = FunctionalityScope.Unknown;

    [StringLength(2000)]
    public string? UserImpact { get; set; }

    [StringLength(2000)]
    public string? BusinessImpact { get; set; }

    [Range(0, 525600, ErrorMessage = "Estimated time to diagnose must be between 0 and 525600 minutes.")]
    public int? EstimatedMinutesToDiagnose { get; set; }

    [Range(0, 525600, ErrorMessage = "Estimated time to resolve must be between 0 and 525600 minutes.")]
    public int? EstimatedMinutesToResolve { get; set; }

    public bool? HotfixRequired { get; set; }

    [StringLength(4000)]
    public string? WhatILearned { get; set; }

    [StringLength(4000)]
    public string? HowToPrevent { get; set; }

    [StringLength(4000)]
    public string? RecommendedCodingPractice { get; set; }

    [StringLength(4000)]
    public string? RecommendedTestCases { get; set; }

    [StringLength(4000)]
    public string? RecommendedCodeReviewChecks { get; set; }

    [StringLength(4000)]
    public string? RecommendedAiInstructions { get; set; }

    [StringLength(4000)]
    public string? RecommendedAgentOrSkillChanges { get; set; }

    public List<string> Tags { get; set; } = new();
    public List<Guid> RelatedBugIds { get; set; } = new();
    public bool IsReviewed { get; set; }
    public bool AutoRedactSensitiveData { get; set; }
}

public sealed class BugSearchFilter
{
    public string? SearchText { get; set; }
    public string? ApplicationName { get; set; }
    public string? TechnologyFramework { get; set; }
    public Guid? CategoryId { get; set; }
    public BugSeverity? Severity { get; set; }
    public BugStatus? Status { get; set; }
    public DateTime? DateFromUtc { get; set; }
    public DateTime? DateToUtc { get; set; }
    public string? ArchitecturalLayer { get; set; }
    public DevelopmentSource? DevelopmentSource { get; set; }
    public string? AiAgent { get; set; }
    public string? AiModel { get; set; }
    public string? DevelopmentPhase { get; set; }
    public RootCauseConfidence? RootCauseConfidence { get; set; }
    public string? Tag { get; set; }
    public string SortBy { get; set; } = "DateDiscovered";
    public bool SortDescending { get; set; } = true;
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public sealed record BugFilterFacetsDto(
    IReadOnlyList<string> Applications,
    IReadOnlyList<string> Technologies,
    IReadOnlyList<string> ArchitecturalLayers,
    IReadOnlyList<string> AiAgents,
    IReadOnlyList<string> AiModels,
    IReadOnlyList<string> DevelopmentPhases,
    IReadOnlyList<string> Tags);

public sealed record SimilarBugMatchDto(
    Guid BugId,
    string BugCode,
    string Title,
    string ApplicationName,
    BugSeverity Severity,
    string? PrimaryCategoryName,
    double SimilarityScore,
    bool IsPotentialDuplicate,
    IReadOnlyList<string> MatchReasons,
    string? WhatILearned,
    string? HowToPrevent);

public sealed record BugStatisticsDto(
    int TotalBugs,
    int BugsThisMonth,
    int BugsThisYear,
    int UnreviewedCount,
    int ConfirmedRootCauseCount,
    int HotfixCount,
    double? AverageMinutesToDiagnose,
    double? AverageMinutesToResolve,
    IReadOnlyDictionary<string, int> ByCategory,
    IReadOnlyDictionary<string, int> ByApplication,
    IReadOnlyDictionary<string, int> BySeverity,
    IReadOnlyDictionary<string, int> ByLayer,
    IReadOnlyDictionary<string, int> ByDevelopmentSource,
    string StatisticalCaveat);

public sealed record BugSaveOutcome(
    BugDetailDto Bug,
    IReadOnlyList<SensitiveDataFinding> SensitiveFindings,
    IReadOnlyList<SimilarBugMatchDto> PotentialDuplicates);
