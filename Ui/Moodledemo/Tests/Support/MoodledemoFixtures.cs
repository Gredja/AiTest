using System.Text.Json;

namespace Ui.Moodledemo.Tests.Support;

internal static class MoodledemoFixtures
{
    private static readonly IReadOnlyList<string> _defaultTitleScripts = ["Latin"];

    // must match the Ui.csproj output path exactly — the CI runner's filesystem is case-sensitive
    private static readonly string _fixturePath = Path.Combine(
        AppContext.BaseDirectory, "Moodledemo", "Fixtures", "expected-langs.json");

    private static readonly FixtureRoot _root = JsonSerializer.Deserialize<FixtureRoot>(
        System.IO.File.ReadAllText(_fixturePath),
        new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
        ?? throw new InvalidOperationException($"fixture file not found or invalid: {_fixturePath}");

    private static string EnglishCode =>
        _root.DefaultCode
        ?? throw new InvalidOperationException("fixture field 'defaultCode' is missing");

    internal static IReadOnlyList<LocaleExpectation> Home => _root.Home;

    internal static IReadOnlyList<LocaleExpectation> LoginPage => _root.LoginPage;

    internal static IReadOnlyList<LoginLabelExpectation> LoginLabels =>
        _root.LoginLabels
        ?? throw new InvalidOperationException("fixture section 'loginLabels' is missing");

    internal static IReadOnlyList<NavLabelExpectation> NavLabels =>
        _root.NavLabels
        ?? throw new InvalidOperationException("fixture section 'navLabels' is missing");

    internal static IReadOnlyList<string> CalendarPageCodes =>
        _root.CalendarPageCodes
        ?? throw new InvalidOperationException("fixture section 'calendarPageCodes' is missing");

    internal static ScenarioCodes Scenarios =>
        _root.ScenarioCodes
        ?? throw new InvalidOperationException("fixture section 'scenarioCodes' is missing");

    internal static LocaleExpectation English =>
        Home.Single(expectation => expectation.Code == EnglishCode);

    internal static IReadOnlyList<string> TitleScriptsFor(string code) =>
        _root.TitleScripts is not null && _root.TitleScripts.TryGetValue(code, out var scripts)
            ? scripts
            : _defaultTitleScripts;

    private sealed record FixtureRoot(
        string? DefaultCode,
        List<LocaleExpectation> Home,
        List<LocaleExpectation> LoginPage,
        List<LoginLabelExpectation>? LoginLabels,
        List<NavLabelExpectation>? NavLabels,
        List<string>? CalendarPageCodes,
        ScenarioCodes? ScenarioCodes,
        Dictionary<string, List<string>>? TitleScripts);
}
