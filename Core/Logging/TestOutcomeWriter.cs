using System.Text;
using System.Text.Json;

namespace Core.Logging;

internal static class TestOutcomeWriter
{
    private static readonly object _sync = new();

    private static readonly Lazy<string> _logPath = new(() => Path.Combine(
        TestRunWorkspace.Resolve(),
        $"{TestRunWorkspace.TestResultLogPrefix}{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Environment.ProcessId}.log"));

    private static StreamWriter? _writer;

    internal static void Write(TestOutcome outcome)
    {
        var line = JsonSerializer.Serialize(new Dictionary<string, object>
        {
            [TestOutcomeFields.Test] = outcome.Name,
            [TestOutcomeFields.Status] = outcome.Status,
            [TestOutcomeFields.DurationMs] = outcome.DurationMilliseconds,
            [TestOutcomeFields.Message] = CredentialRedactor.Redact(CredentialRedactor.RedactPii(outcome.Message)),
            [TestOutcomeFields.Trace] = CredentialRedactor.Redact(CredentialRedactor.RedactPii(outcome.Trace))
        });

        // One shared writer under the lock: a per-line AppendAllText spent the critical
        // section on open/close; AutoFlush keeps the old every-line durability
        lock (_sync)
        {
            _writer ??= new StreamWriter(
                new FileStream(_logPath.Value, FileMode.Append, FileAccess.Write, FileShare.Read),
                new UTF8Encoding(false))
            {
                AutoFlush = true
            };
            _writer.WriteLine(line);
        }
    }
}
