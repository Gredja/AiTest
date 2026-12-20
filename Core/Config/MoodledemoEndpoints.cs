namespace Core.Config;

public static class MoodledemoEndpoints
{
    // Official public Moodle demo (Mount Orange) — fixed site, no per-run override needed
    public const string BaseUrl = "https://school.moodledemo.net";
    public const string HomePath = "/";
    public const string LoginPath = "/login/index.php";
    public const string LogoutPath = "/login/logout.php";
    public const string CalendarPath = "/calendar/view.php";
    // Pinned to September 2026 (unix 1788220800): the month view must always exercise the
    // same long-name month, not whatever the run date happens to be (determinism)
    public const string CalendarMonthQuery = "view=month&time=1788220800";
    public const string MyDashboardPath = "/my/";
    public const string LangQueryKey = "lang";
    public const string UnknownLangCode = "xx_notreal";

    // Single place that joins the fixed base URL with a page path/query
    public static string Url(string pathAndQuery) => $"{BaseUrl}{pathAndQuery}";

    // Every legit page title ends with the site name — transient degraded responses don't
    public const string SiteTitleMarker = "| Mount Orange";
}
