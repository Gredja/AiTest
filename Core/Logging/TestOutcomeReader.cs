using System.Text.Json;

namespace Core.Logging;

internal static class TestOutcomeReader
{
    internal static List<TestOutcome> Read(IReadOnlyCollection<string> logPaths)
    {
        List<TestOutcome> outcomes = [];

        foreach (var logPath in logPaths)
        {
            foreach (var line in SharedFile.ReadLines(logPath))
            {
                var outcome = Parse(line);
                if (outcome is not null)
                {
                    outcomes.Add(outcome);
                }
            }
        }

        return outcomes;
    }

    private static TestOutcome? Parse(string line)
    {
        // Plain log lines are the common case — the prefix check skips them without paying
        // for an exception (JsonDocument has no TryParse on this TFM).
        if (string.IsNullOrWhiteSpace(line) || line[0] != '{')
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(line);
            var root = document.RootElement;

            return new TestOutcome(
                ReadString(root, TestOutcomeFields.Test),
                ReadString(root, TestOutcomeFields.Status),
                ReadInt64(root, TestOutcomeFields.DurationMs),
                ReadString(root, TestOutcomeFields.Message),
                ReadString(root, TestOutcomeFields.Trace));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string ReadString(JsonElement root, string propertyName) =>
        root.TryGetProperty(propertyName, out var property) && property.ValueKind == JsonValueKind.String
            ? property.GetString() ?? string.Empty
            : string.Empty;

    private static long ReadInt64(JsonElement root, string propertyName) =>
        root.TryGetProperty(propertyName, out var property) && property.ValueKind == JsonValueKind.Number
            ? property.GetInt64()
            : 0;
}
