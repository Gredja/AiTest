namespace Gredja.Tools;

internal static class SlackApi
{
    internal const string BaseUrl = "https://slack.com/api";
    internal const string AuthorizationScheme = "Bearer";
    internal const string JsonMediaType = "application/json";

    // Environment variable holding the bot token — read by both ServeSlack and SlackInbox.
    internal const string TokenVariable = "SLACK_BOT_TOKEN";

    // Repo-relative MCP config both tools locate by walking up from the output directory.
    internal const string ConfigRelativePath = "Scripts/mcp-slack/config.json";

    // Slack API response envelope keys.
    internal const string Ok = "ok";
    internal const string Error = "error";
    internal const string Needed = "needed";
    internal const string Provided = "provided";
    internal const string Channels = "channels";
    internal const string Messages = "messages";
    internal const string User = "user";
    internal const string Id = "id";
    internal const string Name = "name";

    // Content-block discriminator shared by the MCP payload builders in both tools.
    internal const string ContentBlockTypeText = "text";
}
