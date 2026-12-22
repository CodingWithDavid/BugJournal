namespace BugJournal.Core.Modules.BugJournal.Domain;

public enum BugSeverity
{
    Low = 1,
    Medium = 2,
    High = 3,
    Critical = 4
}

public enum BugStatus
{
    Captured = 1,
    Investigating = 2,
    Analyzed = 3,
    Resolved = 4,
    Archived = 5
}

public enum RootCauseConfidence
{
    Suspected = 1,
    Confirmed = 2
}

public enum DevelopmentSource
{
    Unknown = 0,
    HumanWritten = 1,
    AiGenerated = 2,
    AiAssisted = 3
}

public enum FunctionalityScope
{
    Unknown = 0,
    NewFunctionality = 1,
    ExistingFunctionality = 2
}

public enum PatternType
{
    CategoryFrequency = 1,
    RecurringRootCause = 2,
    ApplicationHotspot = 3,
    ArchitecturalMistake = 4,
    MissedValidation = 5,
    MissedTesting = 6,
    DetectionFailure = 7,
    PostPreventionRecurrence = 8,
    AiCrossCategory = 9
}

public enum PatternEvidenceKind
{
    ObservedCorrelation = 1,
    ConfirmedRootCause = 2
}

public enum PatternReviewStatus
{
    Detected = 1,
    Confirmed = 2,
    Dismissed = 3,
    Merged = 4
}

public enum PreventionStrategyType
{
    CodingConvention = 1,
    AiInstruction = 2,
    AgentInstruction = 3,
    ReusableSkill = 4,
    CodeReviewChecklistItem = 5,
    UnitTest = 6,
    IntegrationTest = 7,
    StaticAnalysisRule = 8,
    ArchitectureRule = 9,
    AutomatedValidation = 10,
    DeploymentValidation = 11,
    AcceptanceCriteriaImprovement = 12
}

public enum PreventionPriority
{
    Low = 1,
    Medium = 2,
    High = 3,
    Critical = 4
}

public enum PreventionStatus
{
    Proposed = 1,
    Planned = 2,
    InProgress = 3,
    Implemented = 4,
    Verified = 5,
    Retired = 6
}

public enum HarnessTargetType
{
    AgentsMd = 1,
    GitHubCopilotInstructions = 2,
    AgentDefinition = 3,
    ReusableSkill = 4,
    CodeReviewPrompt = 5,
    TestingPrompt = 6,
    AcceptanceCriteriaTemplate = 7,
    ProductionReadinessChecklist = 8
}
