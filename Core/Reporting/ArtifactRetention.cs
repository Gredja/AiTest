using Core.Config;
using Core.Logging;

namespace Core.Reporting;

internal static class ArtifactRetention
{
    internal const int RetentionDays = 7;
    internal const string AllFilesSearchPattern = "*";

    // Part-files are orphaned only when an audit dies before Step 4; the skill's pre-spawn
    // clear covers the next run, this covers the case where there is no next run.
    private const string AuditPartsDirName = "gredja-audit";

    internal static void CleanupAccumulated(string? root)
    {
        if (root is null)
        {
            return;
        }

        DeleteOlderThan(Path.Combine(root, TestConfig.AllureResultsDirName));
        DeleteOlderThan(Path.Combine(root, TestConfig.ResultsDirName));
        DeleteOlderThan(Path.Combine(root, ".mimocode", "reviews"));
        DeleteOlderThan(Path.Combine(Path.GetTempPath(), AuditPartsDirName));
    }

    private static void DeleteOlderThan(string directory)
    {
        if (!Directory.Exists(directory))
        {
            return;
        }

        var cutoff = DateTime.UtcNow.AddDays(-RetentionDays);
        foreach (var file in Directory.EnumerateFiles(directory, AllFilesSearchPattern, SearchOption.AllDirectories))
        {
            if (File.GetLastWriteTimeUtc(file) < cutoff)
            {
                try
                {
                    File.Delete(file);
                }
                catch (IOException exception)
                {
                    ActionLogger.Logger.Warning(exception, "Failed to delete old artifact {File}", file);
                }
                catch (UnauthorizedAccessException exception)
                {
                    ActionLogger.Logger.Warning(exception, "Failed to delete old artifact {File}", file);
                }
            }
        }
    }
}
