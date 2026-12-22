using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BugJournal.Core.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261222165810_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AspNetRoles",
            columns: table => new
            {
                Id = table.Column<string>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                NormalizedName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                ConcurrencyStamp = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetRoles", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUsers",
            columns: table => new
            {
                Id = table.Column<string>(type: "TEXT", nullable: false),
                DisplayName = table.Column<string>(type: "TEXT", nullable: false),
                UserName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                NormalizedUserName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                Email = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                NormalizedEmail = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                EmailConfirmed = table.Column<bool>(type: "INTEGER", nullable: false),
                PasswordHash = table.Column<string>(type: "TEXT", nullable: true),
                SecurityStamp = table.Column<string>(type: "TEXT", nullable: true),
                ConcurrencyStamp = table.Column<string>(type: "TEXT", nullable: true),
                PhoneNumber = table.Column<string>(type: "TEXT", nullable: true),
                PhoneNumberConfirmed = table.Column<bool>(type: "INTEGER", nullable: false),
                TwoFactorEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                LockoutEnd = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                LockoutEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                AccessFailedCount = table.Column<int>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUsers", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "BugCategories",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                GroupName = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 160, nullable: false),
                Description = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                IsSeeded = table.Column<bool>(type: "INTEGER", nullable: false),
                IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                DisplayOrder = table.Column<int>(type: "INTEGER", nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BugCategories", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "BugPatterns",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                FingerprintKey = table.Column<string>(type: "TEXT", maxLength: 240, nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 240, nullable: false),
                Description = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: false),
                PatternType = table.Column<int>(type: "INTEGER", nullable: false),
                EvidenceKind = table.Column<int>(type: "INTEGER", nullable: false),
                ReviewStatus = table.Column<int>(type: "INTEGER", nullable: false),
                MergedIntoPatternId = table.Column<Guid>(type: "TEXT", nullable: true),
                IsAiGenerated = table.Column<bool>(type: "INTEGER", nullable: false),
                OccurrenceCount = table.Column<int>(type: "INTEGER", nullable: false),
                AffectedApplications = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                SeverityDistributionJson = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                FirstOccurrenceUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                MostRecentOccurrenceUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                RecommendedPreventionSummary = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: false),
                ReviewNotes = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                LastAnalyzedUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BugPatterns", x => x.Id);
                table.ForeignKey(
                    name: "FK_BugPatterns_BugPatterns_MergedIntoPatternId",
                    column: x => x.MergedIntoPatternId,
                    principalTable: "BugPatterns",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "AspNetRoleClaims",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                RoleId = table.Column<string>(type: "TEXT", nullable: false),
                ClaimType = table.Column<string>(type: "TEXT", nullable: true),
                ClaimValue = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetRoleClaims", x => x.Id);
                table.ForeignKey(
                    name: "FK_AspNetRoleClaims_AspNetRoles_RoleId",
                    column: x => x.RoleId,
                    principalTable: "AspNetRoles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserClaims",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                UserId = table.Column<string>(type: "TEXT", nullable: false),
                ClaimType = table.Column<string>(type: "TEXT", nullable: true),
                ClaimValue = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserClaims", x => x.Id);
                table.ForeignKey(
                    name: "FK_AspNetUserClaims_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserLogins",
            columns: table => new
            {
                LoginProvider = table.Column<string>(type: "TEXT", nullable: false),
                ProviderKey = table.Column<string>(type: "TEXT", nullable: false),
                ProviderDisplayName = table.Column<string>(type: "TEXT", nullable: true),
                UserId = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserLogins", x => new { x.LoginProvider, x.ProviderKey });
                table.ForeignKey(
                    name: "FK_AspNetUserLogins_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserRoles",
            columns: table => new
            {
                UserId = table.Column<string>(type: "TEXT", nullable: false),
                RoleId = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserRoles", x => new { x.UserId, x.RoleId });
                table.ForeignKey(
                    name: "FK_AspNetUserRoles_AspNetRoles_RoleId",
                    column: x => x.RoleId,
                    principalTable: "AspNetRoles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_AspNetUserRoles_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserTokens",
            columns: table => new
            {
                UserId = table.Column<string>(type: "TEXT", nullable: false),
                LoginProvider = table.Column<string>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                Value = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserTokens", x => new { x.UserId, x.LoginProvider, x.Name });
                table.ForeignKey(
                    name: "FK_AspNetUserTokens_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "BugEntries",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                BugCode = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                Title = table.Column<string>(type: "TEXT", maxLength: 240, nullable: false),
                Description = table.Column<string>(type: "TEXT", nullable: true),
                ApplicationName = table.Column<string>(type: "TEXT", maxLength: 160, nullable: false),
                ProductionEnvironment = table.Column<string>(type: "TEXT", maxLength: 120, nullable: true),
                DateDiscoveredUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                DateRecordedUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                DateResolvedUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                Severity = table.Column<int>(type: "INTEGER", nullable: false),
                Status = table.Column<int>(type: "INTEGER", nullable: false),
                ApplicationVersion = table.Column<string>(type: "TEXT", maxLength: 80, nullable: true),
                RelatedIssueUrl = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                RelatedRepository = table.Column<string>(type: "TEXT", maxLength: 300, nullable: true),
                RelatedPullRequest = table.Column<string>(type: "TEXT", maxLength: 300, nullable: true),
                RelatedFileOrComponent = table.Column<string>(type: "TEXT", maxLength: 400, nullable: true),
                ProgrammingLanguage = table.Column<string>(type: "TEXT", maxLength: 80, nullable: true),
                TechnologyFramework = table.Column<string>(type: "TEXT", maxLength: 160, nullable: true),
                ArchitecturalLayer = table.Column<string>(type: "TEXT", maxLength: 120, nullable: true),
                ErrorMessage = table.Column<string>(type: "TEXT", nullable: true),
                StackTrace = table.Column<string>(type: "TEXT", nullable: true),
                ExpectedBehavior = table.Column<string>(type: "TEXT", nullable: true),
                ActualBehavior = table.Column<string>(type: "TEXT", nullable: true),
                StepsToReproduce = table.Column<string>(type: "TEXT", nullable: true),
                CodeSnippetBefore = table.Column<string>(type: "TEXT", nullable: true),
                CodeSnippetAfter = table.Column<string>(type: "TEXT", nullable: true),
                PrimaryCategoryId = table.Column<Guid>(type: "TEXT", nullable: true),
                TechnicalRootCause = table.Column<string>(type: "TEXT", nullable: true),
                ContributingFactors = table.Column<string>(type: "TEXT", nullable: true),
                WhyIntroduced = table.Column<string>(type: "TEXT", nullable: true),
                WhyNotDetected = table.Column<string>(type: "TEXT", nullable: true),
                OriginatedPhase = table.Column<string>(type: "TEXT", maxLength: 120, nullable: true),
                DetectionShouldHaveOccurredPhase = table.Column<string>(type: "TEXT", maxLength: 120, nullable: true),
                RootCauseConfidence = table.Column<int>(type: "INTEGER", nullable: false),
                IsAiClassified = table.Column<bool>(type: "INTEGER", nullable: false),
                DevelopmentSource = table.Column<int>(type: "INTEGER", nullable: false),
                AiToolUsed = table.Column<string>(type: "TEXT", maxLength: 120, nullable: true),
                AiModelUsed = table.Column<string>(type: "TEXT", maxLength: 120, nullable: true),
                AgentResponsible = table.Column<string>(type: "TEXT", maxLength: 120, nullable: true),
                DevelopmentWorkflow = table.Column<string>(type: "TEXT", maxLength: 160, nullable: true),
                HadAcceptanceCriteria = table.Column<bool>(type: "INTEGER", nullable: true),
                HadAutomatedTests = table.Column<bool>(type: "INTEGER", nullable: true),
                HadCodeReview = table.Column<bool>(type: "INTEGER", nullable: true),
                FunctionalityScope = table.Column<int>(type: "INTEGER", nullable: false),
                UserImpact = table.Column<string>(type: "TEXT", nullable: true),
                BusinessImpact = table.Column<string>(type: "TEXT", nullable: true),
                EstimatedMinutesToDiagnose = table.Column<int>(type: "INTEGER", nullable: true),
                EstimatedMinutesToResolve = table.Column<int>(type: "INTEGER", nullable: true),
                HotfixRequired = table.Column<bool>(type: "INTEGER", nullable: true),
                WhatILearned = table.Column<string>(type: "TEXT", nullable: true),
                HowToPrevent = table.Column<string>(type: "TEXT", nullable: true),
                RecommendedCodingPractice = table.Column<string>(type: "TEXT", nullable: true),
                RecommendedTestCases = table.Column<string>(type: "TEXT", nullable: true),
                RecommendedCodeReviewChecks = table.Column<string>(type: "TEXT", nullable: true),
                RecommendedAiInstructions = table.Column<string>(type: "TEXT", nullable: true),
                RecommendedAgentOrSkillChanges = table.Column<string>(type: "TEXT", nullable: true),
                ContainsSensitiveDataWarning = table.Column<bool>(type: "INTEGER", nullable: false),
                IsReviewed = table.Column<bool>(type: "INTEGER", nullable: false),
                CreatedByUserId = table.Column<string>(type: "TEXT", maxLength: 128, nullable: true),
                UpdatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BugEntries", x => x.Id);
                table.ForeignKey(
                    name: "FK_BugEntries_BugCategories_PrimaryCategoryId",
                    column: x => x.PrimaryCategoryId,
                    principalTable: "BugCategories",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "PreventionStrategies",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Title = table.Column<string>(type: "TEXT", maxLength: 240, nullable: false),
                Description = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: false),
                StrategyType = table.Column<int>(type: "INTEGER", nullable: false),
                RelatedPatternId = table.Column<Guid>(type: "TEXT", nullable: true),
                RecommendedAction = table.Column<string>(type: "TEXT", maxLength: 3000, nullable: false),
                TargetApplicationOrTechnology = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                TargetCategoryId = table.Column<Guid>(type: "TEXT", nullable: true),
                Priority = table.Column<int>(type: "INTEGER", nullable: false),
                Status = table.Column<int>(type: "INTEGER", nullable: false),
                DateCreatedUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                DateImplementedUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                VerificationMethod = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                ImplementationEvidence = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                IsAiSuggested = table.Column<bool>(type: "INTEGER", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PreventionStrategies", x => x.Id);
                table.ForeignKey(
                    name: "FK_PreventionStrategies_BugCategories_TargetCategoryId",
                    column: x => x.TargetCategoryId,
                    principalTable: "BugCategories",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_PreventionStrategies_BugPatterns_RelatedPatternId",
                    column: x => x.RelatedPatternId,
                    principalTable: "BugPatterns",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "BugEntryRelations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                SourceBugEntryId = table.Column<Guid>(type: "TEXT", nullable: false),
                TargetBugEntryId = table.Column<Guid>(type: "TEXT", nullable: false),
                RelationType = table.Column<string>(type: "TEXT", maxLength: 60, nullable: false),
                IsAiSuggested = table.Column<bool>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BugEntryRelations", x => x.Id);
                table.ForeignKey(
                    name: "FK_BugEntryRelations_BugEntries_SourceBugEntryId",
                    column: x => x.SourceBugEntryId,
                    principalTable: "BugEntries",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_BugEntryRelations_BugEntries_TargetBugEntryId",
                    column: x => x.TargetBugEntryId,
                    principalTable: "BugEntries",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "BugEntrySecondaryCategories",
            columns: table => new
            {
                BugEntryId = table.Column<Guid>(type: "TEXT", nullable: false),
                BugCategoryId = table.Column<Guid>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BugEntrySecondaryCategories", x => new { x.BugEntryId, x.BugCategoryId });
                table.ForeignKey(
                    name: "FK_BugEntrySecondaryCategories_BugCategories_BugCategoryId",
                    column: x => x.BugCategoryId,
                    principalTable: "BugCategories",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_BugEntrySecondaryCategories_BugEntries_BugEntryId",
                    column: x => x.BugEntryId,
                    principalTable: "BugEntries",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "BugEntryTags",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                BugEntryId = table.Column<Guid>(type: "TEXT", nullable: false),
                Tag = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false),
                NormalizedTag = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BugEntryTags", x => x.Id);
                table.ForeignKey(
                    name: "FK_BugEntryTags_BugEntries_BugEntryId",
                    column: x => x.BugEntryId,
                    principalTable: "BugEntries",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "BugPatternEntries",
            columns: table => new
            {
                BugPatternId = table.Column<Guid>(type: "TEXT", nullable: false),
                BugEntryId = table.Column<Guid>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BugPatternEntries", x => new { x.BugPatternId, x.BugEntryId });
                table.ForeignKey(
                    name: "FK_BugPatternEntries_BugEntries_BugEntryId",
                    column: x => x.BugEntryId,
                    principalTable: "BugEntries",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_BugPatternEntries_BugPatterns_BugPatternId",
                    column: x => x.BugPatternId,
                    principalTable: "BugPatterns",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PreventionStrategyBugs",
            columns: table => new
            {
                PreventionStrategyId = table.Column<Guid>(type: "TEXT", nullable: false),
                BugEntryId = table.Column<Guid>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PreventionStrategyBugs", x => new { x.PreventionStrategyId, x.BugEntryId });
                table.ForeignKey(
                    name: "FK_PreventionStrategyBugs_BugEntries_BugEntryId",
                    column: x => x.BugEntryId,
                    principalTable: "BugEntries",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_PreventionStrategyBugs_PreventionStrategies_PreventionStrategyId",
                    column: x => x.PreventionStrategyId,
                    principalTable: "PreventionStrategies",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AspNetRoleClaims_RoleId",
            table: "AspNetRoleClaims",
            column: "RoleId");

        migrationBuilder.CreateIndex(
            name: "RoleNameIndex",
            table: "AspNetRoles",
            column: "NormalizedName",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AspNetUserClaims_UserId",
            table: "AspNetUserClaims",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_AspNetUserLogins_UserId",
            table: "AspNetUserLogins",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_AspNetUserRoles_RoleId",
            table: "AspNetUserRoles",
            column: "RoleId");

        migrationBuilder.CreateIndex(
            name: "EmailIndex",
            table: "AspNetUsers",
            column: "NormalizedEmail");

        migrationBuilder.CreateIndex(
            name: "UserNameIndex",
            table: "AspNetUsers",
            column: "NormalizedUserName",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_BugCategories_GroupName_Name",
            table: "BugCategories",
            columns: new[] { "GroupName", "Name" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_BugEntries_ApplicationName",
            table: "BugEntries",
            column: "ApplicationName");

        migrationBuilder.CreateIndex(
            name: "IX_BugEntries_ArchitecturalLayer",
            table: "BugEntries",
            column: "ArchitecturalLayer");

        migrationBuilder.CreateIndex(
            name: "IX_BugEntries_BugCode",
            table: "BugEntries",
            column: "BugCode",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_BugEntries_DateDiscoveredUtc",
            table: "BugEntries",
            column: "DateDiscoveredUtc");

        migrationBuilder.CreateIndex(
            name: "IX_BugEntries_DateRecordedUtc",
            table: "BugEntries",
            column: "DateRecordedUtc");

        migrationBuilder.CreateIndex(
            name: "IX_BugEntries_DevelopmentSource",
            table: "BugEntries",
            column: "DevelopmentSource");

        migrationBuilder.CreateIndex(
            name: "IX_BugEntries_PrimaryCategoryId",
            table: "BugEntries",
            column: "PrimaryCategoryId");

        migrationBuilder.CreateIndex(
            name: "IX_BugEntries_RootCauseConfidence",
            table: "BugEntries",
            column: "RootCauseConfidence");

        migrationBuilder.CreateIndex(
            name: "IX_BugEntries_Severity",
            table: "BugEntries",
            column: "Severity");

        migrationBuilder.CreateIndex(
            name: "IX_BugEntries_Status",
            table: "BugEntries",
            column: "Status");

        migrationBuilder.CreateIndex(
            name: "IX_BugEntryRelations_SourceBugEntryId_TargetBugEntryId",
            table: "BugEntryRelations",
            columns: new[] { "SourceBugEntryId", "TargetBugEntryId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_BugEntryRelations_TargetBugEntryId",
            table: "BugEntryRelations",
            column: "TargetBugEntryId");

        migrationBuilder.CreateIndex(
            name: "IX_BugEntrySecondaryCategories_BugCategoryId",
            table: "BugEntrySecondaryCategories",
            column: "BugCategoryId");

        migrationBuilder.CreateIndex(
            name: "IX_BugEntryTags_BugEntryId_NormalizedTag",
            table: "BugEntryTags",
            columns: new[] { "BugEntryId", "NormalizedTag" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_BugEntryTags_NormalizedTag",
            table: "BugEntryTags",
            column: "NormalizedTag");

        migrationBuilder.CreateIndex(
            name: "IX_BugPatternEntries_BugEntryId",
            table: "BugPatternEntries",
            column: "BugEntryId");

        migrationBuilder.CreateIndex(
            name: "IX_BugPatterns_FingerprintKey",
            table: "BugPatterns",
            column: "FingerprintKey",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_BugPatterns_MergedIntoPatternId",
            table: "BugPatterns",
            column: "MergedIntoPatternId");

        migrationBuilder.CreateIndex(
            name: "IX_BugPatterns_PatternType",
            table: "BugPatterns",
            column: "PatternType");

        migrationBuilder.CreateIndex(
            name: "IX_BugPatterns_ReviewStatus",
            table: "BugPatterns",
            column: "ReviewStatus");

        migrationBuilder.CreateIndex(
            name: "IX_PreventionStrategies_Priority",
            table: "PreventionStrategies",
            column: "Priority");

        migrationBuilder.CreateIndex(
            name: "IX_PreventionStrategies_RelatedPatternId",
            table: "PreventionStrategies",
            column: "RelatedPatternId");

        migrationBuilder.CreateIndex(
            name: "IX_PreventionStrategies_Status",
            table: "PreventionStrategies",
            column: "Status");

        migrationBuilder.CreateIndex(
            name: "IX_PreventionStrategies_StrategyType",
            table: "PreventionStrategies",
            column: "StrategyType");

        migrationBuilder.CreateIndex(
            name: "IX_PreventionStrategies_TargetCategoryId",
            table: "PreventionStrategies",
            column: "TargetCategoryId");

        migrationBuilder.CreateIndex(
            name: "IX_PreventionStrategyBugs_BugEntryId",
            table: "PreventionStrategyBugs",
            column: "BugEntryId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AspNetRoleClaims");

        migrationBuilder.DropTable(
            name: "AspNetUserClaims");

        migrationBuilder.DropTable(
            name: "AspNetUserLogins");

        migrationBuilder.DropTable(
            name: "AspNetUserRoles");

        migrationBuilder.DropTable(
            name: "AspNetUserTokens");

        migrationBuilder.DropTable(
            name: "BugEntryRelations");

        migrationBuilder.DropTable(
            name: "BugEntrySecondaryCategories");

        migrationBuilder.DropTable(
            name: "BugEntryTags");

        migrationBuilder.DropTable(
            name: "BugPatternEntries");

        migrationBuilder.DropTable(
            name: "PreventionStrategyBugs");

        migrationBuilder.DropTable(
            name: "AspNetRoles");

        migrationBuilder.DropTable(
            name: "AspNetUsers");

        migrationBuilder.DropTable(
            name: "BugEntries");

        migrationBuilder.DropTable(
            name: "PreventionStrategies");

        migrationBuilder.DropTable(
            name: "BugCategories");

        migrationBuilder.DropTable(
            name: "BugPatterns");
    }
}
