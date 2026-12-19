using System.Globalization;
using System.Text.Json;
using Microsoft.Playwright;
using static Gredja.Tools.LocatorDumpAxReader;

namespace Gredja.Tools;

// Behaviour mirrors the retired locator-dump.mjs: same CLI flags, same stdout line format,
// same stderr progress lines — parity diffs against the node version are the acceptance test.
internal static class LocatorDump
{
    private const int PollIntervalMs = 100;
    private const int PostClickSettleMs = 400;
    private const int ViewportWidth = 1400;
    private const int ViewportHeight = 900;
    private const string DefaultSameSite = "Lax";
    private const string ChromiumDirPrefix = "chromium-";
    private const string RootPath = "/";
    private const string DispatchMouseEventMethod = "Input.dispatchMouseEvent";
    private const string ObjectIdParam = "objectId";


    private static readonly HashSet<string> _clickableRoles =
    [
        "button", "link", "menuitem", "menuitemcheckbox", "menuitemradio",
        "checkbox", "tab", "summary", "combobox", "option"
    ];

    // Any run of whitespace — collapses accessible-name padding before comparison.
    private static readonly string[] _platformDirectories = ["chrome-win64", "chrome-win", "chrome-linux"];

    internal static async Task<int> RunAsync(string[] arguments)
    {
        try
        {
            var options = LocatorDumpOptions.Parse(arguments);
            if (options.IsHelpRequested || options.Url is null)
            {
                Console.WriteLine(LocatorDumpOptions.Usage());

                return options.IsHelpRequested ? 0 : 1;
            }

            return await DumpAsync(options);
        }
        catch (Exception exception) when (exception is LocatorDumpException
                                          or PlaywrightException
                                          or IOException)
        {
            Console.Error.WriteLine(exception.Message);

            return 1;
        }
    }


    private static string? ResolveStatePath(LocatorDumpOptions options)
    {
        if (options.IsAnonymous)
        {
            return null;
        }

        if (options.State is null)
        {
            return File.Exists(LocatorDumpOptions.DefaultStatePath) ? LocatorDumpOptions.DefaultStatePath : null;
        }

        if (!File.Exists(options.State))
        {
            throw new LocatorDumpException($"state file not found: {options.State}");
        }

        return options.State;
    }

    private static string FindChromiumExecutable()
    {
        var overridePath = Environment.GetEnvironmentVariable("CHROMIUM_PATH");
        if (overridePath is not null)
        {
            if (File.Exists(overridePath))
            {
                return overridePath;
            }

            throw new LocatorDumpException($"CHROMIUM_PATH does not exist: {overridePath}");
        }

        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var msPlaywrightRoot = string.IsNullOrEmpty(localAppData)
            ? null
            : Path.Combine(localAppData, "ms-playwright");
        if (msPlaywrightRoot is null || !Directory.Exists(msPlaywrightRoot))
        {
            throw new LocatorDumpException(
                "ms-playwright browsers not found — run Scripts/install-playwright.ps1 or set CHROMIUM_PATH");
        }

        var executableName = OperatingSystem.IsWindows() ? "chrome.exe" : "chrome";
        var chromiumDirectories = Directory.GetDirectories(msPlaywrightRoot)
            .Select(Path.GetFileName)
            .Select(directory => (Directory: directory!, Match: ParseChromiumDirectory(directory!)))
            .Where(entry => entry.Match is not null)
            .OrderByDescending(entry => entry.Match)
            .ToList();

        foreach (var entry in chromiumDirectories)
        {
            foreach (var platformDirectory in _platformDirectories)
            {
                var candidate = Path.Combine(msPlaywrightRoot, entry.Directory, platformDirectory, executableName);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        throw new LocatorDumpException(
            $"no chromium executable under {msPlaywrightRoot} — run Scripts/install-playwright.ps1");
    }

    private static long? ParseChromiumDirectory(string directory)
    {
        if (!directory.StartsWith(ChromiumDirPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        return long.TryParse(directory[ChromiumDirPrefix.Length..], NumberStyles.None, CultureInfo.InvariantCulture,
            out var revision)
            ? revision
            : null;
    }

    private static List<Cookie> LoadStorageStateCookies(string statePath)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(statePath));
        var cookies = new List<Cookie>();
        if (!document.RootElement.TryGetProperty("cookies", out var cookieElements)
            || cookieElements.ValueKind != JsonValueKind.Array)
        {
            return cookies;
        }

        foreach (var element in cookieElements.EnumerateArray())
        {
            var sameSiteText = element.TryGetProperty("sameSite", out var sameSiteElement)
                               && sameSiteElement.ValueKind == JsonValueKind.String
                ? sameSiteElement.GetString() ?? DefaultSameSite
                : DefaultSameSite;
            Enum.TryParse<SameSiteAttribute>(sameSiteText, ignoreCase: true, out var sameSite);

            cookies.Add(new Cookie
            {
                Name = element.GetProperty("name").GetString() ?? string.Empty,
                Value = element.GetProperty("value").GetString() ?? string.Empty,
                Domain = element.GetProperty("domain").GetString() ?? string.Empty,
                Path = element.TryGetProperty("path", out var pathElement) ? pathElement.GetString() ?? RootPath : RootPath,
                Expires = element.TryGetProperty("expires", out var expiresElement)
                    ? (float)expiresElement.GetDouble()
                    : -1,
                HttpOnly = element.TryGetProperty("httpOnly", out var httpOnlyElement) && httpOnlyElement.GetBoolean(),
                Secure = element.TryGetProperty("secure", out var secureElement) && secureElement.GetBoolean(),
                SameSite = sameSite
            });
        }

        return cookies;
    }

    private static async Task<int> DumpAsync(LocatorDumpOptions options)
    {
        var statePath = ResolveStatePath(options);
        var executablePath = FindChromiumExecutable();
        Console.Error.WriteLine($"chromium: {executablePath}");
        Console.Error.WriteLine(statePath is not null ? $"state: {statePath}" : "state: anonymous");

        using var playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
        {
            Headless = !options.IsHeaded,
            ExecutablePath = executablePath,
            Args =
            [
                "--no-first-run",
                "--no-default-browser-check",
                "--disable-extensions",
                "--disable-sync",
                "--disable-translate",
                "--disable-background-networking",
                "--metrics-recording-only",
                "--mute-audio"
            ]
        });
        await using var context = await browser.NewContextAsync(new BrowserNewContextOptions
        {
            ViewportSize = new ViewportSize { Width = ViewportWidth, Height = ViewportHeight }
        });

        if (statePath is not null)
        {
            var cookies = LoadStorageStateCookies(statePath);
            if (cookies.Count > 0)
            {
                await context.AddCookiesAsync([.. cookies]);
            }
        }

        var page = await context.NewPageAsync();

        Console.Error.WriteLine($"navigating: {options.Url}");
        try
        {
            await page.GotoAsync(options.Url!, new PageGotoOptions { Timeout = options.TimeoutMs });
        }
        catch (PlaywrightException exception)
        {
            throw new LocatorDumpException($"navigation failed: {exception.Message}");
        }

        if (options.WaitFor is not null)
        {
            await WaitForInnerTextAsync(page, options.WaitFor, options.TimeoutMs);
        }

        var session = await context.NewCDPSessionAsync(page);
        if (options.WaitForAx is not null)
        {
            await WaitForAxTextAsync(session, options.WaitForAx, options.TimeoutMs);
        }

        foreach (var clickText in options.Clicks)
        {
            await PerformClickAsync(session, clickText, options.TimeoutMs);
        }

        var nodes = await GetAxNodesAsync(session);
        var lines = nodes
            .Select(node => FormatElement(node, options.IsStaticTextIncluded))
            .Where(line => line is not null)
            .ToList();
        Console.WriteLine(string.Join('\n', lines));
        Console.Error.WriteLine($"dumped {lines.Count} elements");

        return 0;
    }

    private static string LastErrorDetail(Exception? error) =>
        error is not null ? $" (last error: {error.Message})" : string.Empty;

    private static async Task WaitForInnerTextAsync(IPage page, string text, int timeoutMs)
    {
        var expression =
            $"document.body ? document.body.innerText.toLowerCase().includes({JsonString(text.ToLowerInvariant())}) : false";
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        Exception? lastError = null;
        while (DateTime.UtcNow < deadline)
        {
            try
            {
                if (await page.EvaluateAsync<bool>(expression))
                {
                    return;
                }

                lastError = null;
            }
            catch (PlaywrightException exception)
            {
                lastError = exception;
            }

            await Task.Delay(PollIntervalMs);
        }

        var detail = LastErrorDetail(lastError);
        throw new LocatorDumpException(
            $"timed out after {timeoutMs}ms waiting for text \"{text}\"{detail}");
    }

    private static async Task WaitForAxTextAsync(ICDPSession session, string text, int timeoutMs)
    {
        var needle = text.ToLowerInvariant();
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        Exception? lastError = null;
        while (DateTime.UtcNow < deadline)
        {
            try
            {
                var nodes = await GetAxNodesAsync(session);
                var match = nodes.FirstOrDefault(node =>
                    AxName(node).ToLowerInvariant().Contains(needle, StringComparison.Ordinal));
                if (match.ValueKind is not JsonValueKind.Undefined and not JsonValueKind.Null)
                {
                    Console.Error.WriteLine(
                        $"ax-text found in [{AxRole(match)}] {JsonString(AxName(match))}");

                    return;
                }

                lastError = null;
            }
            catch (PlaywrightException exception)
            {
                lastError = exception;
            }

            await Task.Delay(PollIntervalMs);
        }

        var detail = LastErrorDetail(lastError);
        throw new LocatorDumpException(
            $"timed out after {timeoutMs}ms waiting for accessibility-tree text \"{text}\"{detail}");
    }

    private static async Task PerformClickAsync(ICDPSession session, string clickText, int timeoutMs)
    {
        // the click target may render after the tree first changes (late menus, pickers),
        // so keep looking for it until the deadline instead of failing on the first miss
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        JsonElement node = default;
        var found = false;
        while (DateTime.UtcNow < deadline)
        {
            node = await FindClickableNodeAsync(session, clickText);
            if (node.ValueKind is JsonValueKind.Object)
            {
                found = true;
                break;
            }

            await Task.Delay(PollIntervalMs);
        }

        if (!found)
        {
            throw new LocatorDumpException(
                $"--click \"{clickText}\": no visible clickable element whose accessible name contains it within {timeoutMs}ms");
        }

        Console.Error.WriteLine($"clicking: [{AxRole(node)}] {JsonString(AxName(node))}");
        var before = await TreeSignatureAsync(session);

        var clicked = false;
        if (node.TryGetProperty("backendDOMNodeId", out var backendNodeId)
            && backendNodeId.ValueKind is JsonValueKind.Number)
        {
            try
            {
                await ClickViaDomAsync(session, backendNodeId.GetInt32());
                clicked = true;
            }
            catch (PlaywrightException)
            {
                // DOM click unavailable — fall through to the mouse-click path below
                clicked = false;
            }
        }

        if (!clicked && !await TryClickViaMouseAsync(session, node))
        {
            throw new LocatorDumpException(
                $"--click \"{clickText}\": cannot resolve a click position for the element");
        }

        Exception? lastError = null;
        DateTime? changedAt = null;
        string? lastChangedSignature = null;
        while (DateTime.UtcNow < deadline)
        {
            await Task.Delay(PollIntervalMs);
            try
            {
                var after = await TreeSignatureAsync(session);
                if (after != before && changedAt is null)
                {
                    changedAt = DateTime.UtcNow;
                }

                // wait until the tree stops changing after the click: menus render their items
                // in a second frame, and a dump right after the first change would miss them
                if (changedAt is not null
                    && after == lastChangedSignature
                    && (DateTime.UtcNow - changedAt.Value).TotalMilliseconds >= PostClickSettleMs)
                {
                    return;
                }

                lastChangedSignature = after;
                lastError = null;
            }
            catch (PlaywrightException exception)
            {
                lastError = exception;
            }
        }

        var detail = LastErrorDetail(lastError);
        if (changedAt is null)
        {
            throw new LocatorDumpException(
                $"--click \"{clickText}\": accessibility tree did not change within {timeoutMs}ms after the click{detail}");
        }

        throw new LocatorDumpException(
            $"--click \"{clickText}\": accessibility tree kept changing for {timeoutMs}ms after the click{detail}");
    }

    private static async Task<JsonElement> FindClickableNodeAsync(ICDPSession session, string text)
    {
        var nodes = await GetAxNodesAsync(session);
        var candidates = new List<JsonElement>();
        foreach (var node in nodes)
        {
            var role = AxRole(node);
            if (!_clickableRoles.Contains(role) || !IsVisibleAxNode(node))
            {
                continue;
            }

            var name = NormalizeWhitespace(AxName(node));
            if (!string.IsNullOrEmpty(name))
            {
                candidates.Add(node);
            }
        }

        // case-sensitive exact match first: page sidebars often carry an "Edit labels"
        // link next to the "Edit Labels" picker button, and a substring would hit the link
        foreach (var node in candidates)
        {
            if (NormalizeWhitespace(AxName(node)) == text)
            {
                return node;
            }
        }

        var needle = text.ToLowerInvariant();
        foreach (var node in candidates)
        {
            if (NormalizeWhitespace(AxName(node)).ToLowerInvariant().Contains(needle, StringComparison.Ordinal))
            {
                return node;
            }
        }

        return default;
    }

    private static async Task ClickViaDomAsync(ICDPSession session, int backendNodeId)
    {
        var resolved = await session.SendAsync("DOM.resolveNode",
            new Dictionary<string, object> { ["backendNodeId"] = backendNodeId });
        var objectId = resolved!.Value.GetProperty("object").GetProperty(ObjectIdParam).GetString()!;
        try
        {
            await session.SendAsync("Runtime.callFunctionOn", new Dictionary<string, object>
            {
                [ObjectIdParam] = objectId,
                ["functionDeclaration"] =
                    "function() { this.scrollIntoView({ block: \"center\" }); this.click(); return true }",
                ["returnByValue"] = true
            });
        }
        finally
        {
            try
            {
                await session.SendAsync("Runtime.releaseObject", new Dictionary<string, object>
                {
                    [ObjectIdParam] = objectId
                });
            }
            catch (PlaywrightException exception)
            {
                // releasing a stale object must not mask the click result
                Console.Error.WriteLine($"releaseObject failed: {exception.Message}");
            }
        }
    }

    private static async Task<bool> TryClickViaMouseAsync(ICDPSession session, JsonElement node)
    {
        if (!node.TryGetProperty("bounds", out var bounds)
            || bounds.ValueKind is not JsonValueKind.Object
            || !TryGetBounds(bounds, out var x, out var y, out var width, out var height)
            || width <= 0
            || height <= 0)
        {
            return false;
        }

        var centerX = x + width / 2;
        var centerY = y + height / 2;
        await session.SendAsync(DispatchMouseEventMethod, new Dictionary<string, object>
        {
            ["type"] = "mouseMoved",
            ["x"] = centerX,
            ["y"] = centerY
        });
        await session.SendAsync(DispatchMouseEventMethod, new Dictionary<string, object>
        {
            ["type"] = "mousePressed",
            ["x"] = centerX,
            ["y"] = centerY,
            ["button"] = "left",
            ["clickCount"] = 1
        });
        await session.SendAsync(DispatchMouseEventMethod, new Dictionary<string, object>
        {
            ["type"] = "mouseReleased",
            ["x"] = centerX,
            ["y"] = centerY,
            ["button"] = "left",
            ["clickCount"] = 1
        });

        return true;
    }

    private static bool TryGetBounds(JsonElement bounds, out double x, out double y, out double width,
        out double height)
    {
        x = 0;
        y = 0;
        width = 0;
        height = 0;

        return bounds.TryGetProperty("x", out var xElement) && xElement.ValueKind is JsonValueKind.Number
            && bounds.TryGetProperty("y", out var yElement) && yElement.ValueKind is JsonValueKind.Number
            && bounds.TryGetProperty("width", out var widthElement)
            && widthElement.ValueKind is JsonValueKind.Number
            && bounds.TryGetProperty("height", out var heightElement)
            && heightElement.ValueKind is JsonValueKind.Number
            && (x = xElement.GetDouble()) >= 0
            && (y = yElement.GetDouble()) >= 0
            && (width = widthElement.GetDouble()) >= 0
            && (height = heightElement.GetDouble()) >= 0;
    }

}
