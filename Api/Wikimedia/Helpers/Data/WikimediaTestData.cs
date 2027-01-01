namespace Api.Wikimedia.Helpers;

public static class WikimediaTestData
{
    public const string WikipediaSitename = "Wikipedia";
    public const string WikidataSitename = "Wikidata";
    public const string GeneratorPrefix = "MediaWiki";

    public const string WikipediaSearchTerm = "test";
    public const string WikidataSearchTerm = "Wikipedia";

    public const string BadToken = "notavalidtoken";
    public const string AnonCsrfToken = "+\\";

    public const string ErrorMissingParam = "missingparam";
    public const string ErrorMustPostParams = "mustpostparams";
    public const string ErrorBadToken = "badtoken";
    public const string ErrorBadValue = "badvalue";
    public const string ErrorNoSuchEntity = "no-such-entity";
    public const string ErrorParamMissing = "param-missing";
    public const string ErrorInvalidSnak = "invalid-snak";
    public const string ErrorBadInteger = "badinteger";
    public const string ErrorMissingTitle = "missingtitle";

    public const string MissingTitleInfo = "One of the parameters \"title\" and \"pageid\" is required.";
    public const string MissingTokenInfo = "The \"token\" parameter must be set.";
    public const string BadTokenInfo = "Invalid CSRF token.";
    public const string CaptchaMarker = "\"type\":\"hcaptcha\"";
    public const string ThrottleErrorMarker = "acct_creation_throttle_hit-temp";

    public const string SnakValueType = "value";
    public const string WikidataPropertyId = "P31";
    public const string InvalidSnakValue = "Q5";
    public const string ValidItemSnakValue = "{\"entity-type\":\"item\",\"entity-id\":\"Q5\"}";

    public const string WikidataLabelLanguage = "en";

    public const string ExistingUser = "Gredja";
    public const string MissingUser = "NoSuchUserZx99";

    public static readonly string[] PositiveSearchTerms = ["test", "sandbox", "wikimedia", "wikidata", "hello", "main page"];

    public const string NoResultsTerm = "zzqqxxnonexistent987654";

    public static readonly string[] OpensearchTerms = ["te", "sandbox", "wikidata", "wiki", "data"];

    public static readonly (string Id, string Label)[] ExistingEntities =
    [
        ("Q6", "Wikipedia:What we do on this wiki"),
        ("Q42", "Douglas Adams"),
        ("Q137", "The Shining"),
        ("Q30", "Athens"),
        ("Q31", "Athens"),
        ("Q213573", "Wikipedia"),
        ("Q32", "Athens")
    ];

    public static readonly string[] MissingEntityIds = ["Q1", "Q5"];

    public static readonly string[] PositiveEntitySearchTerms = ["Wikipedia", "Athens", "sandbox"];

    public const string PrefixSearchPrefix = "San";
    public const string ParseTitle = "Sandbox";
    public const string BadIntegerValue = "abc";
    public const string ProbeEditText = "probe";
}
