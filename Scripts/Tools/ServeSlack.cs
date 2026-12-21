using System.Net.Http.Headers;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Gredja.Tools;

// Mirrors the retired mcp-slack/server.mjs one-to-one for the
// original two tools: same handshake, error codes, tool schemas, stderr-only
// diagnostics — stdout carries the protocol exclusively.
internal static class ServeSlack
{
    private const string ServerName = "slack-local";
    private const string ServerVersion = "1.3.0";
    private const string DefaultProtocolVersion = "2024-11-05";
    private const int DefaultChannelLimit = 50;
    private const int DefaultHistoryLimit = 10;
    private const int MinLimit = 1;
    private const int ChannelListMaxLimit = 200;
    private const int HistoryMaxLimit = 100;
    private const int JsonRpcParseError = -32700;
    private const int JsonRpcInternalError = -32603;
    private const int JsonRpcMethodNotFound = -32601;
    private const string MissingValueFallback = "none";

    private const string MessageTs = "ts";

    private static class ToolNames
    {
        internal const string PostMessage = "post_message";
        internal const string ListChannels = "list_channels";
        internal const string GetChannelHistory = "get_channel_history";
    }

    private static class ToolParams
    {
        internal const string Channel = "channel";
        internal const string Text = "text";
        internal const string Blocks = "blocks";
        internal const string Attachments = "attachments";
        internal const string Limit = "limit";
    }

    private static class Rpc
    {
        internal const string Jsonrpc = "jsonrpc";
        internal const string Version = "2.0";
        internal const string Id = "id";
        internal const string Params = "params";
        internal const string Error = "error";
        internal const string Message = "message";
        internal const string Code = "code";
        internal const string ProtocolVersion = "protocolVersion";
        internal const string Tools = "tools";
    }

    private static class Schema
    {
        internal const string Type = "type";
        internal const string Description = "description";
        internal const string Name = "name";
        internal const string InputSchema = "inputSchema";
        internal const string Properties = "properties";
        internal const string Required = "required";
        internal const string Items = "items";
        internal const string Minimum = "minimum";
        internal const string Maximum = "maximum";
        internal const string Object = "object";
        internal const string Array = "array";
        internal const string String = "string";
        internal const string Integer = "integer";
    }

    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never
    };

    internal static async Task<int> RunAsync()
    {
        var defaultChannel = ReadDefaultChannel();

        Console.Error.WriteLine($"{ServerName} {ServerVersion} listening on stdio");

        string? line;
        while ((line = await Console.In.ReadLineAsync()) is not null)
        {
            // JS trim() strips a leading U+FEFF (BOM some shells prepend to the pipe); .NET Trim() does not
            var trimmed = line.Trim().TrimStart('﻿');
            if (string.IsNullOrEmpty(trimmed))
            {
                continue;
            }

            JsonDocument message;
            try
            {
                message = JsonDocument.Parse(trimmed);
            }
            catch (JsonException)
            {
                await SendAsync(new JsonObject
                {
                    [Rpc.Jsonrpc] = Rpc.Version,
                    [Rpc.Id] = null,
                    [Rpc.Error] = new JsonObject { [Rpc.Code] = JsonRpcParseError, [Rpc.Message] = "Parse error" }
                });
                continue;
            }

            using (message)
            {
                try
                {
                    await HandleAsync(message.RootElement, defaultChannel);
                }
                catch (Exception exception) when (exception is HttpRequestException
                                                  or InvalidOperationException
                                                  or IOException
                                                  or TaskCanceledException
                                                  or JsonException)
                {
                    JsonElement? id = message.RootElement.TryGetProperty(Rpc.Id, out var idElement)
                                      && idElement.ValueKind is not JsonValueKind.Undefined
                        ? idElement.Clone()
                        : null;
                    if (id is not null)
                    {
                        await SendAsync(new JsonObject
                        {
                            [Rpc.Jsonrpc] = Rpc.Version,
                            [Rpc.Id] = ToNode(id.Value),
                            [Rpc.Error] = new JsonObject { [Rpc.Code] = JsonRpcInternalError, [Rpc.Message] = exception.Message }
                        });
                    }
                }
            }
        }

        return 0;
    }

    private static async Task HandleAsync(JsonElement message, string? defaultChannel)
    {
        if (!message.TryGetProperty(Rpc.Id, out var idElement) || idElement.ValueKind is JsonValueKind.Undefined)
        {
            return;
        }

        var id = idElement.Clone();
        var method = message.TryGetProperty("method", out var methodElement)
            ? methodElement.GetString() ?? string.Empty
            : string.Empty;

        if (method == "initialize")
        {
            var protocolVersion = DefaultProtocolVersion;
            if (message.TryGetProperty(Rpc.Params, out var initParams)
                && initParams.ValueKind is JsonValueKind.Object
                && initParams.TryGetProperty(Rpc.ProtocolVersion, out var requested)
                && requested.ValueKind is JsonValueKind.String)
            {
                protocolVersion = requested.GetString() ?? DefaultProtocolVersion;
            }

            await ReplyAsync(id, new JsonObject
            {
                [Rpc.ProtocolVersion] = protocolVersion,
                ["capabilities"] = new JsonObject { [Rpc.Tools] = new JsonObject() },
                ["serverInfo"] = new JsonObject { [Schema.Name] = ServerName, ["version"] = ServerVersion }
            });

            return;
        }

        if (method == "ping")
        {
            await ReplyAsync(id, new JsonObject());

            return;
        }

        if (method == "tools/list")
        {
            await ReplyAsync(id, new JsonObject { [Rpc.Tools] = BuildToolSchemas() });

            return;
        }

        if (method == "tools/call")
        {
            var toolName = string.Empty;
            if (message.TryGetProperty(Rpc.Params, out var callParams)
                && callParams.ValueKind is JsonValueKind.Object
                && callParams.TryGetProperty(Schema.Name, out var nameElement))
            {
                toolName = nameElement.GetString() ?? string.Empty;
            }

            var argumentsElement = callParams.ValueKind is JsonValueKind.Object
                                   && callParams.TryGetProperty("arguments", out var argsElement)
                ? argsElement
                : default;

            try
            {
                var result = await CallToolAsync(toolName, argumentsElement, defaultChannel);
                await ReplyAsync(id, result);
            }
            catch (Exception exception) when (exception is HttpRequestException
                                              or InvalidOperationException
                                              or IOException
                                              or TaskCanceledException
                                              or JsonException)
            {
                await ReplyAsync(id, ToolResult(exception.Message, isError: true));
            }

            return;
        }

        await ReplyAsyncError(id, JsonRpcMethodNotFound, $"Method not found: {method}");
    }

    private static async Task<JsonObject> CallToolAsync(string toolName, JsonElement arguments, string? defaultChannel)
    {
        if (toolName == ToolNames.PostMessage)
        {
            var channel = ReadString(arguments, ToolParams.Channel) ?? defaultChannel;
            if (string.IsNullOrEmpty(channel))
            {
                throw new InvalidOperationException(
                    "No channel given and no defaultChannel in Scripts/mcp-slack/config.json");
            }

            foreach (var field in new[] { ToolParams.Blocks, ToolParams.Attachments })
            {
                // node guard verbatim: property present (even null) must be an array
                if (TryGetProperty(arguments, field, out var fieldElement)
                    && fieldElement.ValueKind is not JsonValueKind.Array)
                {
                    throw new InvalidOperationException($"Invalid {field}: expected an array of Slack objects");
                }
            }

            var payload = new JsonObject
            {
                [ToolParams.Channel] = channel,
                [ToolParams.Text] = ReadString(arguments, ToolParams.Text) ?? string.Empty
            };
            if (TryGetProperty(arguments, ToolParams.Blocks, out var blocks))
            {
                payload[ToolParams.Blocks] = ToNode(blocks);
            }

            if (TryGetProperty(arguments, ToolParams.Attachments, out var attachments))
            {
                payload[ToolParams.Attachments] = ToNode(attachments);
            }

            var response = await SlackPostAsync("/chat.postMessage", payload);
            var postedChannel = response.GetProperty(ToolParams.Channel).GetString();
            var timestamp = response.GetProperty(MessageTs).GetString();

            return ToolResult($"Message posted to {postedChannel} at {timestamp}");
        }

        if (toolName == ToolNames.ListChannels)
        {
            var limit = DefaultChannelLimit;
            if (TryGetProperty(arguments, ToolParams.Limit, out var limitElement)
                && limitElement.ValueKind is JsonValueKind.Number)
            {
                limit = limitElement.GetInt32();
            }

            var response = await SlackGetAsync(
                $"/conversations.list?types=public_channel&exclude_archived=true&limit={limit}");
            var lines = new List<string>();
            if (response.TryGetProperty(SlackApi.Channels, out var channels)
                && channels.ValueKind is JsonValueKind.Array)
            {
                foreach (var channel in channels.EnumerateArray())
                {
                    lines.Add($"{channel.GetProperty(SlackApi.Id).GetString()}\t{channel.GetProperty(SlackApi.Name).GetString()}");
                }
            }

            return ToolResult(lines.Count > 0 ? string.Join('\n', lines) : "No channels visible to the bot");
        }

        if (toolName == ToolNames.GetChannelHistory)
        {
            var channel = ReadString(arguments, ToolParams.Channel);
            if (string.IsNullOrEmpty(channel))
            {
                throw new InvalidOperationException(
                    "channel is required (channel ID C... — use list_channels to find it)");
            }

            var limit = DefaultHistoryLimit;
            if (TryGetProperty(arguments, ToolParams.Limit, out var limitElement)
                && limitElement.ValueKind is JsonValueKind.Number)
            {
                limit = limitElement.GetInt32();
            }

            var response = await SlackGetAsync(
                $"/conversations.history?channel={Uri.EscapeDataString(channel)}&limit={limit}");
            var lines = new List<string>();
            if (response.TryGetProperty(SlackApi.Messages, out var messages)
                && messages.ValueKind is JsonValueKind.Array)
            {
                foreach (var message in messages.EnumerateArray())
                {
                    var ts = message.TryGetProperty(MessageTs, out var tsElement) ? tsElement.GetString() : string.Empty;
                    var user = message.TryGetProperty(SlackApi.User, out var userElement) ? userElement.GetString() : "unknown";
                    var text = message.TryGetProperty(ToolParams.Text, out var textElement) ? textElement.GetString() : string.Empty;
                    lines.Add($"{ts}\t{user}\t{text}");
                }
            }

            return ToolResult(lines.Count > 0 ? string.Join('\n', lines) : "No messages in channel");
        }

        throw new InvalidOperationException($"Unknown tool: {toolName}");
    }

    private static JsonObject ToolResult(string text, bool isError = false)
    {
        var result = new JsonObject
        {
            ["content"] = new JsonArray(new JsonObject { [Schema.Type] = SlackApi.ContentBlockTypeText, [ToolParams.Text] = text })
        };
        if (isError)
        {
            result["isError"] = true;
        }

        return result;
    }

    private static async Task<JsonElement> SlackPostAsync(string path, JsonObject payload)
    {
        using var client = CreateSlackClient();
        var content = new StringContent(payload.ToJsonString(_jsonOptions), Encoding.UTF8, SlackApi.JsonMediaType);
        using var response = await client.PostAsync($"{SlackApi.BaseUrl}{path}", content);

        return await ReadSlackResponseAsync(response, path);
    }

    private static async Task<JsonElement> SlackGetAsync(string pathAndQuery)
    {
        using var client = CreateSlackClient();
        using var response = await client.GetAsync($"{SlackApi.BaseUrl}{pathAndQuery}");

        return await ReadSlackResponseAsync(response, pathAndQuery);
    }

    private static HttpClient CreateSlackClient()
    {
        var token = Environment.GetEnvironmentVariable(SlackApi.TokenVariable);
        if (string.IsNullOrEmpty(token))
        {
            throw new InvalidOperationException(
                $"{SlackApi.TokenVariable} environment variable is not set — run Scripts/sync-secrets.ps1 in the launching shell (Infisical pull, in-memory)");
        }

        var client = new HttpClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(SlackApi.AuthorizationScheme, token);

        return client;
    }

    private static async Task<JsonElement> ReadSlackResponseAsync(HttpResponseMessage response, string path)
    {
        var body = await response.Content.ReadAsStringAsync();
        using var payload = JsonDocument.Parse(body);
        var root = payload.RootElement.Clone();

        var isOk = response.IsSuccessStatusCode
                   && (!root.TryGetProperty(SlackApi.Ok, out var ok) || ok.ValueKind is not JsonValueKind.False);
        if (isOk)
        {
            return root;
        }

        var httpFallback = $"HTTP {(int)response.StatusCode}";
        var slackError = root.TryGetProperty(SlackApi.Error, out var errorElement) && errorElement.ValueKind is JsonValueKind.String
            ? errorElement.GetString() ?? httpFallback
            : httpFallback;
        var details = string.Empty;
        if (root.TryGetProperty(SlackApi.Needed, out var needed))
        {
            var provided = root.TryGetProperty(SlackApi.Provided, out var providedElement)
                ? providedElement.GetString() ?? MissingValueFallback
                : MissingValueFallback;
            details = $" (needed: {needed.GetString()}; provided: {provided})";
        }

        throw new InvalidOperationException($"Slack API {path} failed: {slackError}{details}");
    }

    private static string ReadDefaultChannel()
    {
        // spawn runs the dll from %TEMP% (BaseDirectory never reaches the repo) but pins the
        // working directory to the repo root — both roots, same as SlackInbox.ReadConfig
        var roots = new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() };
        foreach (var root in roots)
        {
            var directory = new DirectoryInfo(root);
            while (directory is not null)
            {
                var configPath = Path.Combine(directory.FullName, SlackApi.ConfigRelativePath);
                if (File.Exists(configPath))
                {
                    using var document = JsonDocument.Parse(File.ReadAllText(configPath));

                    return document.RootElement.TryGetProperty("defaultChannel", out var channel)
                        ? channel.GetString() ?? string.Empty
                        : string.Empty;
                }

                directory = directory.Parent;
            }
        }

        return string.Empty;
    }

    private static JsonArray BuildToolSchemas()
    {
        var postMessage = new JsonObject
        {
            [Schema.Name] = ToolNames.PostMessage,
            [Schema.Description] =
                "Post a message to a Slack channel the bot is a member of. Omit channel to use the defaultChannel from config.json.",
            [Schema.InputSchema] = new JsonObject
            {
                [Schema.Type] = Schema.Object,
                [Schema.Properties] = new JsonObject
                {
                    [ToolParams.Channel] = new JsonObject
                    {
                        [Schema.Type] = Schema.String,
                        [Schema.Description] = "Channel ID (C...); defaults to defaultChannel in config.json"
                    },
                    [ToolParams.Text] = new JsonObject
                    {
                        [Schema.Type] = Schema.String,
                        [Schema.Description] = "Message text; mrkdwn is supported (fallback/notification preview)"
                    },
                    [ToolParams.Blocks] = new JsonObject
                    {
                        [Schema.Type] = Schema.Array,
                        [Schema.Items] = new JsonObject { [Schema.Type] = Schema.Object },
                        [Schema.Description] = "Optional Block Kit blocks for a rich message (sections, header, actions)"
                    },
                    [ToolParams.Attachments] = new JsonObject
                    {
                        [Schema.Type] = Schema.Array,
                        [Schema.Items] = new JsonObject { [Schema.Type] = Schema.Object },
                        [Schema.Description] = "Optional Slack attachments (e.g. color indicator with embedded blocks)"
                    }
                },
                [Schema.Required] = new JsonArray(ToolParams.Text)
            }
        };

        var listChannels = new JsonObject
        {
            [Schema.Name] = ToolNames.ListChannels,
            [Schema.Description] = "List Slack channels visible to the bot (id and name).",
            [Schema.InputSchema] = new JsonObject
            {
                [Schema.Type] = Schema.Object,
                [Schema.Properties] = new JsonObject
                {
                    [ToolParams.Limit] = new JsonObject
                    {
                        [Schema.Type] = Schema.Integer,
                        [Schema.Description] = $"Maximum number of channels to return ({MinLimit}-{ChannelListMaxLimit})",
                        [Schema.Minimum] = MinLimit,
                        [Schema.Maximum] = ChannelListMaxLimit
                    }
                },
                [Schema.Required] = new JsonArray()
            }
        };

        var getChannelHistory = new JsonObject
        {
            [Schema.Name] = ToolNames.GetChannelHistory,
            [Schema.Description] = "Read recent messages from a Slack channel (requires channels:history). Returns ts, user and text per line, newest first.",
            [Schema.InputSchema] = new JsonObject
            {
                [Schema.Type] = Schema.Object,
                [Schema.Properties] = new JsonObject
                {
                    [ToolParams.Channel] = new JsonObject
                    {
                        [Schema.Type] = Schema.String,
                        [Schema.Description] = "Channel ID (C...) — use list_channels to look it up"
                    },
                    [ToolParams.Limit] = new JsonObject
                    {
                        [Schema.Type] = Schema.Integer,
                        [Schema.Description] = $"Maximum number of messages to return ({MinLimit}-{HistoryMaxLimit})",
                        [Schema.Minimum] = MinLimit,
                        [Schema.Maximum] = HistoryMaxLimit
                    }
                },
                [Schema.Required] = new JsonArray(ToolParams.Channel)
            }
        };

        return [postMessage, listChannels, getChannelHistory];
    }

    private static async Task ReplyAsync(JsonElement id, JsonObject result) =>
        await SendAsync(new JsonObject
        {
            [Rpc.Jsonrpc] = Rpc.Version,
            [Rpc.Id] = ToNode(id),
            ["result"] = result
        });

    private static async Task ReplyAsyncError(JsonElement id, int code, string message) =>
        await SendAsync(new JsonObject
        {
            [Rpc.Jsonrpc] = Rpc.Version,
            [Rpc.Id] = ToNode(id),
            [Rpc.Error] = new JsonObject { [Rpc.Code] = code, [Rpc.Message] = message }
        });

    private static JsonNode ToNode(JsonElement element) =>
        JsonSerializer.SerializeToNode(element)!;

    private static async Task SendAsync(JsonObject payload) =>
        await Console.Out.WriteLineAsync(payload.ToJsonString(_jsonOptions));

    private static string? ReadString(JsonElement arguments, string property) =>
        arguments.ValueKind is JsonValueKind.Object
        && arguments.TryGetProperty(property, out var element)
        && element.ValueKind is JsonValueKind.String
            ? element.GetString()
            : null;

    private static bool TryGetProperty(JsonElement arguments, string property, out JsonElement element)
    {
        if (arguments.ValueKind is JsonValueKind.Object && arguments.TryGetProperty(property, out element))
        {
            return true;
        }

        element = default;

        return false;
    }
}
