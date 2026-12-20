using System.Globalization;

namespace Gredja.Tools;

// CLI surface of locator-dump: every flag, its default and the usage text live here, so the
// browser/CDP driver (LocatorDump) only ever sees a parsed result
internal sealed class LocatorDumpOptions
{
    internal const int DefaultTimeoutMs = 15000;
    internal const string TimeoutUsageError = "--timeout requires a positive number of ms";

    internal static readonly string DefaultStatePath = Path.Combine(".auth", "github-ui-state.json");

    internal string? Url { get; set; }
    internal string? State { get; set; }
    internal bool IsAnonymous { get; set; }
    internal string? WaitFor { get; set; }
    internal string? WaitForAx { get; set; }
    internal List<string> Clicks { get; } = [];
    internal bool IsStaticTextIncluded { get; set; }
    internal int TimeoutMs { get; set; } = DefaultTimeoutMs;
    internal bool IsHeaded { get; set; }
    internal bool IsHelpRequested { get; set; }

    internal static LocatorDumpOptions Parse(string[] argumentList)
    {
        var options = new LocatorDumpOptions();
        for (var index = 0; index < argumentList.Length; index++)
        {
            var argument = argumentList[index];
            if (argument is "-h" or "--help")
            {
                options.IsHelpRequested = true;
            }
            else if (argument == "--state")
            {
                options.State = NextValue(argumentList, ref index, "--state requires a path");
            }
            else if (argument == "--anonymous")
            {
                options.IsAnonymous = true;
            }
            else if (argument == "--waitfor")
            {
                options.WaitFor = NextValue(argumentList, ref index, "--waitfor requires a text");
            }
            else if (argument == "--waitfor-ax")
            {
                options.WaitForAx = NextValue(argumentList, ref index, "--waitfor-ax requires a text");
            }
            else if (argument == "--click")
            {
                options.Clicks.Add(NextValue(argumentList, ref index, "--click requires a text"));
            }
            else if (argument == "--static-text")
            {
                options.IsStaticTextIncluded = true;
            }
            else if (argument == "--timeout")
            {
                var rawTimeout = NextValue(argumentList, ref index, TimeoutUsageError);
                if (!int.TryParse(rawTimeout, NumberStyles.Integer, CultureInfo.InvariantCulture, out var timeoutMs)
                    || timeoutMs <= 0)
                {
                    throw new LocatorDumpException(TimeoutUsageError);
                }

                options.TimeoutMs = timeoutMs;
            }
            else if (argument == "--headed")
            {
                options.IsHeaded = true;
            }
            else if (argument.StartsWith("--", StringComparison.Ordinal))
            {
                throw new LocatorDumpException($"unknown option: {argument}");
            }
            else if (options.Url is not null)
            {
                throw new LocatorDumpException($"unexpected argument: {argument}");
            }
            else
            {
                options.Url = argument;
            }
        }

        return options;
    }

    private static string NextValue(string[] argumentList, ref int index, string error)
    {
        index++;
        if (index >= argumentList.Length)
        {
            throw new LocatorDumpException(error);
        }

        return argumentList[index];
    }

    internal static string Usage() =>
        $"""
        Usage:
          dotnet run --project Scripts/Tools -- locator-dump <url> [options]

        Dumps role + accessible name of interactive elements (for GetByRole/GetByLabel locators).

        Options:
          --state <path>   storageState JSON with cookies
                           (default: {DefaultStatePath} when it exists)
          --anonymous      do not load any state
          --waitfor <text> wait until body innerText contains <text> (case-insensitive)
          --waitfor-ax <text>
                           wait until the accessibility tree contains <text> (case-insensitive);
                           catches content whose text is not innerText (img alt) or renders late
          --click <text>   click the element whose accessible name matches <text> exactly
                           (case-sensitive) or contains it (case-insensitive fallback), then
                           wait for the accessibility tree to change; repeatable — clicks run
                           in order after load/waitfor
          --static-text    also print visible static text nodes (for GetByText authoring)
          --timeout <ms>   navigation/text/click timeout (default: {DefaultTimeoutMs})
          --headed         show the browser window instead of headless
          -h, --help       show this help

        Examples:
          dotnet run --project Scripts/Tools -- locator-dump https://github.com/Gredja/AiTest/issues/new --waitfor "Create new issue"
          dotnet run --project Scripts/Tools -- locator-dump https://github.com/Gredja/AiTest --anonymous
          dotnet run --project Scripts/Tools -- locator-dump https://github.com/o/r/issues/1 --click "Show options" --static-text
        """;
}
