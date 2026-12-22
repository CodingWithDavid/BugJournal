using System.Text.RegularExpressions;

namespace BugJournal.Core.Common.Security;

public sealed record SensitiveDataFinding(
    string FieldName,
    string Category,
    string RedactionToken,
    int MatchCount);

public interface ISensitiveDataGuard
{
    IReadOnlyList<SensitiveDataFinding> ScanField(string fieldName, string? value);
    IReadOnlyList<SensitiveDataFinding> ScanFields(IEnumerable<(string FieldName, string? Value)> fields);
    string? Redact(string? value);
    bool ContainsSensitiveData(string? value);
}

public sealed partial class SensitiveDataGuard : ISensitiveDataGuard
{
    private sealed record DetectionRule(string Category, string RedactionToken, Regex Pattern);

    private static readonly IReadOnlyList<DetectionRule> Rules =
    [
        new("PrivateKey", "[REDACTED:PRIVATE_KEY]", PrivateKeyRegex()),
        new("ConnectionString", "[REDACTED:CONNECTION_STRING]", ConnectionStringRegex()),
        new("JwtToken", "[REDACTED:JWT_TOKEN]", JwtTokenRegex()),
        new("BearerToken", "[REDACTED:BEARER_TOKEN]", BearerTokenRegex()),
        new("ProviderApiKey", "[REDACTED:API_KEY]", ProviderApiKeyRegex()),
        new("SecretAssignment", "[REDACTED:SECRET]", SecretAssignmentRegex()),
        new("Ssn", "[REDACTED:SSN]", SsnRegex()),
        new("PaymentCard", "[REDACTED:CARD_NUMBER]", PaymentCardRegex()),
        new("EmailAddress", "[REDACTED:EMAIL]", EmailRegex())
    ];

    public IReadOnlyList<SensitiveDataFinding> ScanField(string fieldName, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return Array.Empty<SensitiveDataFinding>();
        }

        var findings = new List<SensitiveDataFinding>();
        foreach (var rule in Rules)
        {
            var count = rule.Pattern.Count(value);
            if (count > 0)
            {
                findings.Add(new SensitiveDataFinding(fieldName, rule.Category, rule.RedactionToken, count));
            }
        }

        return findings;
    }

    public IReadOnlyList<SensitiveDataFinding> ScanFields(IEnumerable<(string FieldName, string? Value)> fields)
    {
        var results = new List<SensitiveDataFinding>();
        foreach (var (fieldName, value) in fields)
        {
            results.AddRange(ScanField(fieldName, value));
        }

        return results;
    }

    public string? Redact(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }

        var sanitized = value;
        foreach (var rule in Rules)
        {
            sanitized = rule.Pattern.Replace(sanitized, rule.RedactionToken);
        }

        return sanitized;
    }

    public bool ContainsSensitiveData(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        foreach (var rule in Rules)
        {
            if (rule.Pattern.IsMatch(value))
            {
                return true;
            }
        }

        return false;
    }

    [GeneratedRegex(@"-----BEGIN [A-Z0-9 ]*PRIVATE KEY-----[\s\S]*?-----END [A-Z0-9 ]*PRIVATE KEY-----", RegexOptions.Compiled)]
    private static partial Regex PrivateKeyRegex();

    [GeneratedRegex(@"(?i)((?:Server|Data Source|Host|AccountName)=[^;\r\n]+;(?:[^;\r\n]*;)*?(?:Password|Pwd|AccountKey|SharedAccessKey)=[^;\r\n]+|(?:postgres(?:ql)?|mongodb(?:\+srv)?|sqlserver|mysql|redis|amqps?)://[^\s:@]+:[^\s@]+@[^\s]+)", RegexOptions.Compiled)]
    private static partial Regex ConnectionStringRegex();

    [GeneratedRegex(@"\beyJ[A-Za-z0-9_-]{10,}\.[A-Za-z0-9_-]{10,}\.[A-Za-z0-9_-]{10,}\b", RegexOptions.Compiled)]
    private static partial Regex JwtTokenRegex();

    [GeneratedRegex(@"(?i)\bBearer\s+[A-Za-z0-9\-._~+/]+=*", RegexOptions.Compiled)]
    private static partial Regex BearerTokenRegex();

    [GeneratedRegex(@"\b(?:sk-(?:proj-|live-|test-)?[A-Za-z0-9_-]{20,}|gh[pousr]_[A-Za-z0-9]{20,}|AKIA[0-9A-Z]{16}|AIza[0-9A-Za-z\-_]{35}|xox[baprs]-[0-9A-Za-z-]{10,})\b", RegexOptions.Compiled)]
    private static partial Regex ProviderApiKeyRegex();

    [GeneratedRegex(@"(?i)\b(?:api[_-]?key|access[_-]?token|client[_-]?secret|password|passwd|pwd|secret[_-]?key)\s*[:=]\s*['""]?[^\s'"";,]{6,}['""]?", RegexOptions.Compiled)]
    private static partial Regex SecretAssignmentRegex();

    [GeneratedRegex(@"\b\d{3}-\d{2}-\d{4}\b", RegexOptions.Compiled)]
    private static partial Regex SsnRegex();

    [GeneratedRegex(@"\b(?:\d[ -]*?){13,16}\b", RegexOptions.Compiled)]
    private static partial Regex PaymentCardRegex();

    [GeneratedRegex(@"\b[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}\b", RegexOptions.Compiled)]
    private static partial Regex EmailRegex();
}
