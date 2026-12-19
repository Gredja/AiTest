using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Core.Config;
using Core.Logging;

namespace Core.Reporting;

public static class TestRunReportGenerator
{
    private const int MaxWriteAttempts = 3;
    private const int RetryDelayMilliseconds = 200;
    private const int LogTimeSkewSeconds = 1;
    private const int DurationDecimalPlaces = 3;
    private const double MillisecondsPerSecond = 1000.0;
    private const string ReportPrefix = "TestRunReport-";
    private const string CodeFence = "```";
    private const string LogFileExtension = ".log";
    private const string DurationFormat = "0.###";
    private const string RedactedEmailMarker = "[redacted-email]";

    private static readonly string[] _lineSeparators = ["\r\n", "\n"];

    private static readonly Encoding _reportEncoding = new UTF8Encoding(false);

    // The report is a committed artifact promoted as the nightly test-run artifact —
    // response bodies embedded from action/failure logs must not carry real e-mail addresses
    private static readonly Regex _emailPattern = new(
        @"[\w.+-]+@[\w-]+\.[\w.-]+",
        RegexOptions.Compiled);

    public static void PrepareRun()
    {
        TestRunWorkspace.PrepareRun();
        ArtifactRetention.CleanupAccumulated(ResolveRepositoryRoot());
    }

    public static void Generate()
    {
        var root = ResolveRepositoryRoot();
        if (root is null)
        {
            return;
        }

        var workspace = TestRunWorkspace.Resolve();
        var runStartFile = Path.Combine(workspace, TestRunWorkspace.MarkerFileName);
        if (!File.Exists(runStartFile))
        {
            return;
        }

        var runStart = File.GetLastWriteTime(runStartFile);
        var outcomeLogs = CollectLogs(workspace, runStart, TestRunWorkspace.TestResultLogPrefix);
        var outcomes = TestOutcomeReader.Read(outcomeLogs);
        if (outcomes.Count == 0)
        {
            return;
        }

        var lines = AssembleReportLines(root, workspace, runStart, outcomes);

        var resultsDirectory = Path.Combine(root, TestConfig.ResultsDirName);
        Directory.CreateDirectory(resultsDirectory);
        var reportFile = Path.Combine(resultsDirectory, $"{ReportPrefix}{runStart:yyyyMMdd-HHmmss}.md");
        WriteWithRetry(reportFile, lines);
    }

    private static List<string> AssembleReportLines(
        string root,
        string workspace,
        DateTime runStart,
        List<TestOutcome> outcomes)
    {
        var actionLogs = CollectLogs(workspace, runStart, TestRunWorkspace.ActionLogPrefix);
        var categories = TestSourceCategoryReader.Read(root);
        var rows = BuildRows(outcomes, categories);
        var fixtureByTest = rows
            .Where(row => row.Result == TestStatusNames.DisplayFailed)
            .GroupBy(row => row.Test)
            .ToDictionary(group => group.Key, group => group.First().Fixture);
        var failures = BuildFailures(fixtureByTest, outcomes);
        var failedActions = ActionLogParser.Read(actionLogs, fixtureByTest);

        List<string> lines =
        [
            .. BuildHeader(runStart, workspace, actionLogs.Count),
            .. BuildSummary(rows),
            .. BuildTests(rows),
            .. BuildFailedSection(failures, failedActions)
        ];

        return lines;
    }

    private static string? ResolveRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, TestConfig.SolutionFileName)))
        {
            directory = directory.Parent;
        }

        return directory?.FullName;
    }

    private static List<string> CollectLogs(string workspace, DateTime runStart, string filePrefix) =>
        Directory.EnumerateFiles(workspace)
            .Where(path => Path.GetFileName(path).StartsWith(filePrefix, StringComparison.Ordinal))
            .Where(path => path.EndsWith(LogFileExtension, StringComparison.Ordinal))
            .Where(path => File.GetLastWriteTime(path) >= runStart.AddSeconds(-LogTimeSkewSeconds))
            .Order()
            .ToList();

    private static List<TestRunRow> BuildRows(
        List<TestOutcome> outcomes,
        Dictionary<string, Queue<(string Fixture, string Category)>> categories) =>
        outcomes
            .Select(outcome => CreateRow(outcome, categories))
            .OrderBy(row => row.Fixture)
            .ThenBy(row => row.Test)
            .ToList();

    private static TestRunRow CreateRow(
        TestOutcome outcome,
        Dictionary<string, Queue<(string Fixture, string Category)>> categories)
    {
        var fixture = OutcomeMarker.Unknown;
        var category = OutcomeMarker.Unknown;

        if (categories.TryGetValue(outcome.Name, out var queue) && queue.Count > 0)
        {
            (fixture, category) = queue.Dequeue();
        }

        var duration = Math.Round(outcome.DurationMilliseconds / MillisecondsPerSecond, DurationDecimalPlaces);

        return new TestRunRow(outcome.Name, fixture, category, MapStatus(outcome.Status), duration);
    }

    private static string MapStatus(string status) => status switch
    {
        TestStatusNames.Passed => TestStatusNames.DisplayPassed,
        TestStatusNames.Skipped => TestStatusNames.DisplaySkipped,
        _ => TestStatusNames.DisplayFailed
    };

    private static Dictionary<string, (string Message, string Trace)> BuildFailures(
        Dictionary<string, string> fixtureByTest,
        List<TestOutcome> outcomes)
    {
        var failures = fixtureByTest.Keys.ToDictionary(
            name => name,
            _ => (Message: string.Empty, Trace: string.Empty));

        foreach (var outcome in outcomes.Where(outcome => fixtureByTest.ContainsKey(outcome.Name)))
        {
            if (string.IsNullOrEmpty(failures[outcome.Name].Message))
            {
                failures[outcome.Name] = (outcome.Message, outcome.Trace);
            }
        }

        return failures;
    }

    private const string ReportTimestampFormat = "yyyy-MM-dd HH:mm:ss";

    private static IEnumerable<string> BuildHeader(DateTime runStart, string workspace, int actionLogCount)
    {
        yield return $"# Test Run Report - {DateTimeOffset.UtcNow.ToString(ReportTimestampFormat, CultureInfo.InvariantCulture)} UTC";
        yield return string.Empty;
        yield return $"- Run started: {runStart.ToUniversalTime().ToString(ReportTimestampFormat, CultureInfo.InvariantCulture)} UTC";
        yield return $"- Raw logs: {workspace}";
        yield return $"- Action logs: {actionLogCount}";
        yield return string.Empty;
    }

    private static IEnumerable<string> BuildSummary(List<TestRunRow> rows)
    {
        var total = rows.Count;
        var passed = rows.Count(row => row.Result == TestStatusNames.DisplayPassed);
        var failed = rows.Count(row => row.Result == TestStatusNames.DisplayFailed);
        var skipped = rows.Count(row => row.Result == TestStatusNames.DisplaySkipped);

        yield return "## Summary";
        yield return string.Empty;
        yield return "| Result | Count | Percent |";
        yield return "|--------|------:|--------:|";
        yield return $"| {TestStatusNames.DisplayPassed} | {passed} | {Percent(passed, total)} |";
        yield return $"| {TestStatusNames.DisplayFailed} | {failed} | {Percent(failed, total)} |";
        yield return $"| {TestStatusNames.DisplaySkipped} | {skipped} | {Percent(skipped, total)} |";
        yield return $"| **Total** | **{total}** | **{Percent(total, total)}** |";
        yield return string.Empty;
    }

    private static IEnumerable<string> BuildTests(List<TestRunRow> rows)
    {
        yield return "## Tests";
        yield return string.Empty;
        yield return "| # | Test | Fixture | Category | Result | Duration (s) |";
        yield return "|---|------|---------|----------|--------|-------------|";

        var index = 0;
        foreach (var row in rows)
        {
            index++;
            var test = row.Test.Replace("|", "\\|");
            var duration = row.Duration.ToString(DurationFormat, CultureInfo.InvariantCulture);
            yield return $"| {index} | {test} | {row.Fixture} | {row.Category} | {row.Result} | {duration} |";
        }

        yield return string.Empty;
    }

    private static IEnumerable<string> BuildFailedSection(
        IReadOnlyDictionary<string, (string Message, string Trace)> failures,
        IReadOnlyDictionary<string, List<string>> failedActions)
    {
        yield return "## Failed tests";
        yield return string.Empty;

        if (failures.Count == 0)
        {
            yield return "No failed tests.";
            yield return string.Empty;
            yield break;
        }

        foreach (var test in failures.Keys.OrderBy(name => name, StringComparer.Ordinal))
        {
            foreach (var line in BuildFailedTest(test, failures[test], failedActions[test]))
            {
                yield return line;
            }
        }
    }

    private static IEnumerable<string> BuildFailedTest(
        string test,
        (string Message, string Trace) failure,
        List<string> actions)
    {
        yield return $"### {test}";
        yield return string.Empty;

        foreach (var line in BuildFailureSection(failure))
        {
            yield return line;
        }

        foreach (var line in BuildActionsSection(actions))
        {
            yield return line;
        }
    }

    private static IEnumerable<string> BuildFailureSection((string Message, string Trace) failure)
    {
        yield return CodeFence;

        if (string.IsNullOrWhiteSpace(failure.Message) && string.IsNullOrWhiteSpace(failure.Trace))
        {
            yield return "(no failure details found)";
        }
        else
        {
            foreach (var line in SplitLines(failure.Message))
            {
                yield return RedactPii(line);
            }

            foreach (var line in SplitLines(failure.Trace))
            {
                yield return RedactPii(line);
            }
        }

        yield return CodeFence;
        yield return string.Empty;
    }

    private static IEnumerable<string> BuildActionsSection(List<string> actions)
    {
        yield return "Actions:";
        yield return string.Empty;
        yield return CodeFence;

        if (actions.Count == 0)
        {
            yield return "(no action log entries found for this test)";
        }
        else
        {
            foreach (var action in actions)
            {
                yield return RedactPii(action);
            }
        }

        yield return CodeFence;
        yield return string.Empty;
    }

    private static string RedactPii(string line) =>
        ActionLogHandler.Redact(_emailPattern.Replace(line, RedactedEmailMarker));

    private static IEnumerable<string> SplitLines(string text) =>
        text.Split(_lineSeparators, StringSplitOptions.None);

    private static string Percent(int count, int total) =>
        total == 0 ? "0.0%" : FormattableString.Invariant($"{count * 100.0 / total:F1}%");

    private static void WriteWithRetry(string reportFile, List<string> lines)
    {
        // Two testhosts of one run may generate concurrently — write a per-process temp
        // file and swap it in atomically so the report is never torn or half-overwritten
        var stagingFile = $"{reportFile}.{Environment.ProcessId}.tmp";

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                File.WriteAllLines(stagingFile, lines, _reportEncoding);
                File.Move(stagingFile, reportFile, overwrite: true);

                return;
            }
            catch (IOException) when (attempt < MaxWriteAttempts)
            {
                Thread.Sleep(RetryDelayMilliseconds);
            }
            catch (UnauthorizedAccessException) when (attempt < MaxWriteAttempts)
            {
                Thread.Sleep(RetryDelayMilliseconds);
            }
        }
    }
}
