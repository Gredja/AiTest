namespace Core.Config;

public static class WikimediaUiEndpoints
{
    public static string WikipediaBaseUrl => TestConfig.WikipediaBaseUrl;

    public static string WikidataBaseUrl => TestConfig.WikidataBaseUrl;

    public const string WikipediaMainPagePath = "/wiki/Main_Page";
    public const string WikipediaSearchPath = "/w/index.php";
    public const string WikidataMainPagePath = "/wiki/Main_Page";
    public const string WikidataItemPath = "/wiki/Q6";

    public const string WikipediaSearchQueryFormat = "search={0}&fulltext=1&ns0=1";

    public static string WikipediaMainPage => WikipediaBaseUrl + WikipediaMainPagePath;

    public static string WikipediaSearchResults(string term) =>
        $"{WikipediaBaseUrl}{WikipediaSearchPath}?{string.Format(WikipediaSearchQueryFormat, term)}";

    public static string WikidataMainPage => WikidataBaseUrl + WikidataMainPagePath;

    public static string WikidataQ6Item => WikidataBaseUrl + WikidataItemPath;
}
