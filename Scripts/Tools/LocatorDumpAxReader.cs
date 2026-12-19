using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Gredja.Tools;

// Reads and formats the accessibility tree (role + accessible name, static text, AX waits'// consume it) — the browser/CDP driver in LocatorDump calls into this
internal static class LocatorDumpAxReader
{
    internal static readonly HashSet<string> _interestingRoles =
    [
        "button", "link", "textbox", "searchbox", "combobox", "checkbox", "radio",
        "switch", "tab", "menuitem", "menuitemcheckbox", "menuitemradio", "option",
        "heading", "slider", "spinbutton", "treeitem", "summary", "alert", "status",
        "image"
    ];
    internal static readonly JsonSerializerOptions _jsonStringOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };
    // Any run of whitespace — collapses accessible-name padding before comparison.
    internal static readonly Regex _whitespaceRegex = new(@"\s+");

    internal static async Task<List<JsonElement>> GetAxNodesAsync(ICDPSession session)
    {
        var tree = await session.SendAsync("Accessibility.getFullAXTree");
        var nodes = new List<JsonElement>();
        if (tree is not null && tree.Value.TryGetProperty("nodes", out var nodeArray)
            && nodeArray.ValueKind is JsonValueKind.Array)
        {
            nodes.AddRange(nodeArray.EnumerateArray());
        }

        return nodes;
    }

    internal static async Task<string> TreeSignatureAsync(ICDPSession session) =>
        string.Join('\n', (await GetAxNodesAsync(session)).Select(node => $"{AxRole(node)} :: {AxName(node)}"));

    internal static bool IsVisibleAxNode(JsonElement node) =>
        node.TryGetProperty("ignored", out var ignored) && ignored.ValueKind is JsonValueKind.True
            ? false
            : AxProperty(node, "hidden")?.ValueKind is not JsonValueKind.True;

    internal static string? FormatElement(JsonElement node, bool isStaticTextIncluded)
    {
        var role = AxRole(node);
        if (string.IsNullOrEmpty(role))
        {
            return null;
        }

        if (node.TryGetProperty("ignored", out var ignored) && ignored.ValueKind is JsonValueKind.True)
        {
            return null;
        }

        if (AxProperty(node, "hidden")?.ValueKind is JsonValueKind.True)
        {
            return null;
        }

        var isStaticText = role is "text" or "StaticText";
        if (!isStaticText && !_interestingRoles.Contains(role))
        {
            return null;
        }

        if (isStaticText && !isStaticTextIncluded)
        {
            return null;
        }

        var name = NormalizeWhitespace(AxName(node));
        if (string.IsNullOrEmpty(name))
        {
            return null;
        }

        var details = new List<string>();
        var level = AxProperty(node, "level");
        if (level is { } levelValue && levelValue.ValueKind is not JsonValueKind.Null
                                      && levelValue.ValueKind is not JsonValueKind.Undefined)
        {
            details.Add($"level={FormatAxNumber(levelValue)}");
        }

        if (AxProperty(node, "disabled")?.ValueKind is JsonValueKind.True)
        {
            details.Add("disabled");
        }

        var checkedValue = AxProperty(node, "checked");
        if (checkedValue?.ValueKind is JsonValueKind.True)
        {
            details.Add("checked=true");
        }
        else if (checkedValue is { ValueKind: JsonValueKind.String } checkedElement
                 && checkedElement.GetString() == "mixed")
        {
            details.Add("checked=mixed");
        }

        if (AxProperty(node, "selected")?.ValueKind is JsonValueKind.True)
        {
            details.Add("selected");
        }

        if (AxProperty(node, "expanded")?.ValueKind is JsonValueKind.True)
        {
            details.Add("expanded");
        }

        var detailText = details.Count > 0 ? $" ({string.Join(", ", details)})" : string.Empty;

        return $"- [{role}] {JsonString(name)}{detailText}";
    }

    internal static JsonElement? AxProperty(JsonElement node, string propertyName)
    {
        if (!node.TryGetProperty("properties", out var properties) || properties.ValueKind is not JsonValueKind.Array)
        {
            return null;
        }

        foreach (var entry in properties.EnumerateArray())
        {
            if (entry.TryGetProperty("name", out var entryName)
                && entryName.ValueKind is JsonValueKind.String
                && entryName.GetString() == propertyName
                && entry.TryGetProperty("value", out var axValue)
                && axValue.TryGetProperty("value", out var value))
            {
                return value;
            }
        }

        return null;
    }

    internal static string AxRole(JsonElement node) =>
        node.TryGetProperty("role", out var role)
        && role.TryGetProperty("value", out var roleValue)
        && roleValue.ValueKind is JsonValueKind.String
            ? roleValue.GetString() ?? string.Empty
            : string.Empty;

    internal static string AxName(JsonElement node) =>
        node.TryGetProperty("name", out var name)
        && name.TryGetProperty("value", out var nameValue)
        && nameValue.ValueKind is JsonValueKind.String
            ? nameValue.GetString() ?? string.Empty
            : string.Empty;

    internal static string FormatAxNumber(JsonElement value)
    {
        if (value.ValueKind is not JsonValueKind.Number)
        {
            return value.ToString();
        }

        return value.TryGetInt64(out var integer)
            ? integer.ToString(CultureInfo.InvariantCulture)
            : value.GetDouble().ToString(CultureInfo.InvariantCulture);
    }

    internal static string NormalizeWhitespace(string value) =>
        _whitespaceRegex.Replace(value, " ").Trim();

    internal static string JsonString(string value) => JsonSerializer.Serialize(value, _jsonStringOptions);
}
