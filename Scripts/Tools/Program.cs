namespace Gredja.Tools;

internal static class Program
{
    private const string ValidateSkillVerb = "validate-skill";
    private const string LocatorDumpVerb = "locator-dump";
    private const string ServeSlackVerb = "serve-slack";
    private const string SlackInboxVerb = "slack-inbox";

    private static async Task<int> Main(string[] arguments)
    {
        if (arguments.Length == 2 && arguments[0] == ValidateSkillVerb)
        {
            return new SkillValidator().Run(arguments[1]);
        }

        if (arguments.Length >= 1 && arguments[0] == LocatorDumpVerb)
        {
            return await LocatorDump.RunAsync(arguments.Skip(1).ToArray());
        }

        if (arguments.Length == 1 && arguments[0] == ServeSlackVerb)
        {
            return await ServeSlack.RunAsync();
        }

        if (arguments.Length >= 1 && arguments.Length <= 2 && arguments[0] == SlackInboxVerb)
        {
            return await SlackInbox.RunAsync(arguments.Length == 2 ? arguments[1] : null);
        }

        Console.WriteLine("""
            Gredja tool console — skill validator, locator dump, local Slack MCP server, Slack inbox poller.

            Usage:
              dotnet run --project Scripts/Tools -- validate-skill /path/to/skill-folder
              dotnet run --project Scripts/Tools -- locator-dump <url> [options]   (see --help)
              dotnet run --project Scripts/Tools -- serve-slack                    (stdio MCP server)
              dotnet run --project Scripts/Tools -- slack-inbox [sessionID]        (Slack → live session; no arg = newest main session)

            Exit code 0 = success, 1 = failure, 2 = usage error (validate-skill).
            """);

        return 2;
    }
}
