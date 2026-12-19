using System.Text.RegularExpressions;

namespace Core.Logging;

// Single egress mask for everything that can leave the machine — action logs, the run
// report and Allure results: query credentials, token shapes and e-mail addresses.
// Rules/git.md → Secrets; education/TESTING_PLAYBOOK.md → §5.7 redaction at the source.
public static class CredentialRedactor
{
    private const string QueryReplacement = "$1***";
    private const string TokenReplacement = "<redacted>";
    private const string EmailMarker = "[redacted-email]";

    // Query-string credential names: ?token=... / &password=...
    private static readonly Regex _sensitiveQueryPattern = new(
        @"([?&](?:access_token|private_token|token|client_secret|password|secret)=)[^&#]*",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // Token shapes that must never leave the machine: PATs and Authorization header values
    private static readonly Regex _sensitiveTokenPattern = new(
        @"\b(?:ghp|gho|ghu|ghs|ghr)_[A-Za-z0-9]+|github_pat_[A-Za-z0-9_]+|Bearer\s+\S+",
        RegexOptions.Compiled);

    // Response/failure bodies embedded in committed reports must not carry real addresses
    private static readonly Regex _emailPattern = new(
        @"[\w.+-]+@[\w-]+\.[\w.-]+",
        RegexOptions.Compiled);

    public static string Redact(string value) =>
        _sensitiveTokenPattern.Replace(_sensitiveQueryPattern.Replace(value, QueryReplacement), TokenReplacement);

    public static string RedactPii(string value) => _emailPattern.Replace(value, EmailMarker);
}
