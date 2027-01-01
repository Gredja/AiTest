namespace Core.Config;

public static class WikimediaEndpoints
{
    public static string WikipediaBaseUrl => TestConfig.WikipediaBaseUrl;

    public static string WikidataBaseUrl => TestConfig.WikidataBaseUrl;

    public const string Api = "/w/api.php";

    public const string FormatJson = "json";

    public const string ActionQuery = "query";
    public const string ActionEdit = "edit";
    public const string ActionLogin = "login";
    public const string ActionCreateClaim = "wbcreateclaim";
    public const string ActionSetLabel = "wbsetlabel";
    public const string ActionGetEntities = "wbgetentities";
    public const string ActionParse = "parse";
    public const string ActionOpenSearch = "opensearch";
    public const string ActionSearchEntities = "wbsearchentities";
    public const string ActionGetClaims = "wbgetclaims";
    public const string PropWikitext = "wikitext";
    public const string RvDirNewer = "newer";
    public const string FlagEnabled = "1";
    public const string SearchSandboxTerm = "Sandbox";
    public const string GeneratorSearchValue = "search";
    public const string UipropRights = "rights";

    public const string MetaSiteinfo = "siteinfo";
    public const string MetaUserinfo = "userinfo";
    public const string MetaTokens = "tokens";
    public const string TokenTypeLogin = "login";
    public const string TokenTypeCsrf = "csrf";

    public const string PropRevisions = "revisions";
    public const string RvSlotMain = "main";
    public const string RvPropContentIds = "content|ids";

    public const string ListSearch = "search";
    public const int SearchLimit = 2;

    public const string PropsLabelsClaims = "labels|claims";

    public const string ExistingWikiPageTitle = "Sandbox";
    public const string MissingWikiPageTitle = "NoSuchPageZx99";
    public const string ExistingWikidataEntityId = "Q6";
    public const string ExistingWikidataEntityEnglishLabel = "Wikipedia:What we do on this wiki";
    public const string MissingWikidataEntityId = "Q999999999999";
    public const string MalformedWikidataEntityId = "XYZ";

    public const string PropInfo = "info";
    public const string PropLinks = "links";
    public const string PropLanglinks = "langlinks";
    public const string PropExtracts = "extracts";

    public const string ListAllPages = "allpages";
    public const string ListUsers = "users";
    public const string ListRecentChanges = "recentchanges";
    public const string ListCategoryMembers = "categorymembers";
    public const string ListRandom = "random";
    public const string ListPrefixSearch = "prefixsearch";
    public const string ListAllImages = "allimages";
    public const string ListUserContribs = "usercontribs";
    public const string ListLogEvents = "logevents";
    public const string ListEmbeddedIn = "embeddedin";

    public const string SipropStatistics = "statistics";
    public const string MainNamespace = "0";

    public const string CategoryWithMembers = "Category:Wikipedia";
    public const string MainpageTitle = "Main Page";

    public static readonly string[] DataDrivenWikiTitles =
    [
        "Sandbox",
        "Main Page",
        "Boron",
        "Wikipedia:Test",
        "Module:Time ago",
        "Category:Wikipedia",
        "User:Base",
        "Test"
    ];
}
