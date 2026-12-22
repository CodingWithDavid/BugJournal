using BugJournal.Core.Common.Security;

namespace BugJournal.Tests;

public sealed class SensitiveDataGuardTests
{
    private readonly SensitiveDataGuard _guard = new();

    [Fact]
    public void ScanField_DetectsConnectionStringJwtApiKeyAndPassword()
    {
        var input = """
            Server=prod.db.internal;Database=Ledger;User Id=sa;Password=SuperSecretValue123!;
            Authorization: Bearer eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJzdWIiOiIxMjM0NTY3ODkwIn0.abc123def456ghi789
            api_key=my_production_secret_key_value
            Contact: alice.smith@company.com
            """;

        var findings = _guard.ScanField("StackTrace", input);

        Assert.NotEmpty(findings);
        Assert.Contains(findings, f => f.Category == "ConnectionString");
        Assert.Contains(findings, f => f.Category == "JwtToken");
        Assert.Contains(findings, f => f.Category == "SecretAssignment");
        Assert.Contains(findings, f => f.Category == "EmailAddress");
    }

    [Fact]
    public void Redact_ReplacesSensitiveValuesWithRedactionTokens()
    {
        var input = "Failed connecting with api_key=super_secret_token_99 and user bob@example.org";
        var redacted = _guard.Redact(input);

        Assert.NotNull(redacted);
        Assert.DoesNotContain("super_secret_token_99", redacted);
        Assert.DoesNotContain("bob@example.org", redacted);
        Assert.Contains("[REDACTED:SECRET]", redacted);
        Assert.Contains("[REDACTED:EMAIL]", redacted);
    }

    [Fact]
    public void ScanField_CleanTechnicalText_ReturnsNoFindings()
    {
        var findings = _guard.ScanField("ErrorMessage", "System.NullReferenceException at InvoiceDetail.BuildRenderTree line 42");
        Assert.Empty(findings);
    }
}
