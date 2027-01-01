using System.Text.Json;

namespace Core.Config;

public static class TestConfig
{
    private const string BaseUrlKey = "BaseUrl";
    private const string TestRepoKey = "TestRepo";

    public const string SolutionFileName = "Gredja.slnx";
    public const string AllureResultsDirName = "allure-results";
    public const string ResultsDirName = "TestResults";

    private static readonly Lazy<JsonDocument> _root = new(LoadSettings);

    private static JsonDocument Root => _root.Value;

    private static JsonDocument LoadSettings()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "testsettings.json");

        try
        {
            return JsonDocument.Parse(File.ReadAllText(path));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            throw new InvalidOperationException($"testsettings.json: cannot be read at '{path}'", exception);
        }
    }

    private static JsonElement JsonPlaceholder => GetRequiredSection("JsonPlaceholder");
    private static JsonElement GitHub => GetRequiredSection("GitHub");
    private static JsonElement Ui => GetRequiredSection("Ui");
    private static JsonElement MoodleDemo => GetRequiredSection("MoodleDemo");
    private static JsonElement Wikimedia => GetRequiredSection("Wikimedia");

    public static int MaxResponseTimeMs => GetRequiredInt("MaxResponseTimeMs");

    // Off by default: TLS validation may only be weakened by an explicit per-run opt-in
    public static bool IsSslValidationSkipped =>
        Root.RootElement.TryGetProperty("SkipSslValidation", out var value)
        && value.ValueKind is JsonValueKind.True;

    public static string JsonPlaceholderBaseUrl => GetRequiredString(JsonPlaceholder, BaseUrlKey);

    public static int ExpectedPostCount => GetRequiredInt(JsonPlaceholder, "ExpectedPostCount");
    public static int ExpectedTodoCount => GetRequiredInt(JsonPlaceholder, "ExpectedTodoCount");
    public static int ExpectedAlbumCount => GetRequiredInt(JsonPlaceholder, "ExpectedAlbumCount");
    public static int ExpectedCommentCount => GetRequiredInt(JsonPlaceholder, "ExpectedCommentCount");
    public static int ExpectedPhotoCount => GetRequiredInt(JsonPlaceholder, "ExpectedPhotoCount");
    public static int ExpectedUserCount => GetRequiredInt(JsonPlaceholder, "ExpectedUserCount");

    public static string GitHubBaseUrl => GetRequiredString(GitHub, BaseUrlKey);
    // Rules/git.md → Secrets: the token comes from the environment only — a JSON precedence
    // would put a PAT on disk, which Rules/config.md → Settings files forbids
    public static string GitHubToken => GetRequiredEnvironmentValue("GITHUB_PAT");

    public static string GitHubTestRepo => GetRequiredString(GitHub, TestRepoKey);
    public static string GitHubTestUsername => GetRequiredString(GitHub, "TestUsername");
    public static string GitHubCollaboratorUser => GetRequiredString(GitHub, "CollaboratorUser");

    public static string UiBaseUrl => GetRequiredString(Ui, BaseUrlKey);
    public static bool IsUiHeadless => GetRequiredBool(Ui, "Headless");
    public static string UiStatePath => GetRequiredString(Ui, "StatePath");
    public static string UiUsername => GetRequiredString(Ui, "Username");
    public static string UiTestRepo => GetRequiredString(Ui, TestRepoKey);
    public static string UiLogin => GetRequiredEnvironmentValue("GITHUB_UI_EMAIL");
    public static string UiPassword => GetRequiredEnvironmentValue("GITHUB_UI_PASSWORD");
    public static string UiApiToken => GetRequiredEnvironmentValue("GITHUB_UI_PAT");

    // Public demo accounts of school.moodledemo.net (published on the site, hourly reset)
    public static string MoodleDemoStudentUsername => GetRequiredString(MoodleDemo, "StudentUsername");
    public static string MoodleDemoTeacherUsername => GetRequiredString(MoodleDemo, "TeacherUsername");
    public static string MoodleDemoManagerUsername => GetRequiredString(MoodleDemo, "ManagerUsername");
    public static string MoodleDemoParentUsername => GetRequiredString(MoodleDemo, "ParentUsername");
    public static string MoodleDemoPrivacyOfficerUsername => GetRequiredString(MoodleDemo, "PrivacyOfficerUsername");
    public static string MoodleDemoPassword => GetRequiredString(MoodleDemo, "Password");

    public static string WikipediaBaseUrl => GetRequiredString(Wikimedia, "WikipediaBaseUrl");
    public static string WikidataBaseUrl => GetRequiredString(Wikimedia, "WikidataBaseUrl");

    private static JsonElement GetRequiredSection(string name) =>
        Root.RootElement.TryGetProperty(name, out var section)
            ? section
            : throw new InvalidOperationException($"testsettings.json: missing required section '{name}'");

    private static int GetRequiredInt(string key) => GetRequiredInt(Root.RootElement, key);

    private static int GetRequiredInt(JsonElement section, string key)
    {
        if (!section.TryGetProperty(key, out var value))
        {
            throw MissingRequiredKey(key);
        }

        if (value.ValueKind is not JsonValueKind.Number)
        {
            throw new InvalidOperationException($"testsettings.json: key '{key}' must be an integer");
        }

        return value.GetInt32();
    }

    private static string GetRequiredString(JsonElement section, string key)
    {
        if (!section.TryGetProperty(key, out var value))
        {
            throw MissingRequiredKey(key);
        }

        return value.GetString()
            ?? throw new InvalidOperationException($"testsettings.json: key '{key}' must be a string");
    }

    private static bool GetRequiredBool(JsonElement section, string key)
    {
        if (!section.TryGetProperty(key, out var value))
        {
            throw MissingRequiredKey(key);
        }

        if (value.ValueKind is not JsonValueKind.True and not JsonValueKind.False)
        {
            throw new InvalidOperationException($"testsettings.json: key '{key}' must be a boolean");
        }

        return value.GetBoolean();
    }

    private static InvalidOperationException MissingRequiredKey(string key) =>
        new($"testsettings.json: missing required key '{key}'");

    private static string GetRequiredEnvironmentValue(string key)
    {
        var value = Environment.GetEnvironmentVariable(key);
        if (string.IsNullOrEmpty(value))
        {
            throw new InvalidOperationException($"environment variable '{key}' is not set");
        }

        return value;
    }
}
