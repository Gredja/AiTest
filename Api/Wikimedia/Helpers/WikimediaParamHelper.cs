using Core.Config;
using Core.Helpers;
using Core.Models.Wikimedia;
using static Api.Wikimedia.Helpers.WikimediaTestData;
using static Core.Helpers.ParamHelper;

namespace Api.Wikimedia.Helpers;

public static class WikimediaParamHelper
{
    public static List<RequestDictionaryModel> QueryParams(string action) =>
        [Query(JsonFields.Action, action), Query(JsonFields.Format, WikimediaEndpoints.FormatJson)];

    public static List<RequestDictionaryModel> Meta(string meta) =>
        [Query(JsonFields.Meta, meta)];

    public static List<RequestDictionaryModel> TokenType(string type) =>
        [Query(JsonFields.Type, type)];

    public static List<RequestDictionaryModel> Titles(string title) =>
        [Query(JsonFields.Titles, title)];

    public static List<RequestDictionaryModel> Title(string title) =>
        [Query(JsonFields.Title, title)];

    public static List<RequestDictionaryModel> PageParam(string title) =>
        [Query(JsonFields.Page, title)];

    public static List<RequestDictionaryModel> Revisions() =>
    [
        Query(JsonFields.Prop, WikimediaEndpoints.PropRevisions),
        Query(JsonFields.RvSlots, WikimediaEndpoints.RvSlotMain),
        Query(JsonFields.RvProp, WikimediaEndpoints.RvPropContentIds)
    ];

    public static List<RequestDictionaryModel> RevisionsParams(string title) =>
    [
        .. QueryParams(WikimediaEndpoints.ActionQuery),
        .. Titles(title),
        .. Revisions()
    ];

    public static List<RequestDictionaryModel> SearchList() =>
        [Query(JsonFields.List, WikimediaEndpoints.ListSearch)];

    public static List<RequestDictionaryModel> Search(string term) =>
    [
        Query(JsonFields.SrSearch, term),
        Query(JsonFields.SrLimit, WikimediaEndpoints.SearchLimit)
    ];

    public static List<RequestDictionaryModel> SearchParams(string term) =>
    [
        .. QueryParams(WikimediaEndpoints.ActionQuery),
        .. SearchList(),
        .. Search(term)
    ];

    public static List<RequestDictionaryModel> EntityIds(string ids) =>
        [Query(JsonFields.Ids, ids)];

    public static List<RequestDictionaryModel> EntityLabelsAndClaims(string language) =>
    [
        Query(JsonFields.Props, WikimediaEndpoints.PropsLabelsClaims),
        Query(JsonFields.Languages, language)
    ];

    public static List<RequestDictionaryModel> Token(string token) =>
        [Query(JsonFields.Token, token)];

    public static RequestDictionaryModel Param(string key, object value) => Query(key, value);

    public static List<RequestDictionaryModel> SearchTerm(string term) =>
        [Query(JsonFields.Search, term)];

    public static List<RequestDictionaryModel> Language(string language) =>
        [Query(JsonFields.Language, language)];

    public static List<RequestDictionaryModel> PageInfoParams(string title) =>
    [
        .. QueryParams(WikimediaEndpoints.ActionQuery),
        .. Titles(title),
        Param(JsonFields.Prop, WikimediaEndpoints.PropInfo)
    ];

    public static List<RequestDictionaryModel> AllPagesParams(int limit = 3) =>
    [
        .. QueryParams(WikimediaEndpoints.ActionQuery),
        Param(JsonFields.List, WikimediaEndpoints.ListAllPages),
        Param(JsonFields.ApNamespace, WikimediaEndpoints.MainNamespace),
        Param(JsonFields.ApLimit, limit)
    ];

    public static List<RequestDictionaryModel> StatisticsParams() =>
    [
        .. QueryParams(WikimediaEndpoints.ActionQuery),
        .. Meta(WikimediaEndpoints.MetaSiteinfo),
        Param(JsonFields.Siprop, WikimediaEndpoints.SipropStatistics)
    ];

    public static List<RequestDictionaryModel> ParseParams(string title) =>
    [
        .. QueryParams(WikimediaEndpoints.ActionParse),
        .. PageParam(title),
        Param(JsonFields.Prop, WikimediaEndpoints.PropWikitext)
    ];

    public static List<RequestDictionaryModel> UsersParams(string users) =>
    [
        .. QueryParams(WikimediaEndpoints.ActionQuery),
        Param(JsonFields.List, WikimediaEndpoints.ListUsers),
        Param(JsonFields.UsUsers, users)
    ];

    public static List<RequestDictionaryModel> OpenSearchParams(string term, int limit = 5) =>
    [
        .. QueryParams(WikimediaEndpoints.ActionOpenSearch),
        .. SearchTerm(term),
        Param(JsonFields.Limit, limit)
    ];

    public static List<RequestDictionaryModel> RecentChangesParams(int limit = 3) =>
    [
        .. QueryParams(WikimediaEndpoints.ActionQuery),
        Param(JsonFields.List, WikimediaEndpoints.ListRecentChanges),
        Param(JsonFields.RcLimit, limit)
    ];

    public static List<RequestDictionaryModel> CategoryMembersParams(string category, int limit = 3) =>
    [
        .. QueryParams(WikimediaEndpoints.ActionQuery),
        Param(JsonFields.List, WikimediaEndpoints.ListCategoryMembers),
        Param(JsonFields.CmTitle, category),
        Param(JsonFields.CmLimit, limit)
    ];

    public static List<RequestDictionaryModel> LinksParams(string title, int limit = 5) =>
    [
        .. QueryParams(WikimediaEndpoints.ActionQuery),
        .. Titles(title),
        Param(JsonFields.Prop, WikimediaEndpoints.PropLinks),
        Param(JsonFields.PlLimit, limit)
    ];

    public static List<RequestDictionaryModel> LangLinksParams(string title, int limit = 3) =>
    [
        .. QueryParams(WikimediaEndpoints.ActionQuery),
        .. Titles(title),
        Param(JsonFields.Prop, WikimediaEndpoints.PropLanglinks),
        Param(JsonFields.LlLimit, limit)
    ];

    public static List<RequestDictionaryModel> RandomParams(int limit = 3) =>
    [
        .. QueryParams(WikimediaEndpoints.ActionQuery),
        Param(JsonFields.List, WikimediaEndpoints.ListRandom),
        Param(JsonFields.RnNamespace, WikimediaEndpoints.MainNamespace),
        Param(JsonFields.RnLimit, limit)
    ];

    public static List<RequestDictionaryModel> PrefixParams(string prefix, int limit = 3) =>
    [
        .. QueryParams(WikimediaEndpoints.ActionQuery),
        Param(JsonFields.List, WikimediaEndpoints.ListPrefixSearch),
        Param(JsonFields.PsSearch, prefix),
        Param(JsonFields.PsLimit, limit)
    ];

    public static List<RequestDictionaryModel> AllImagesParams(int limit = 3) =>
    [
        .. QueryParams(WikimediaEndpoints.ActionQuery),
        Param(JsonFields.List, WikimediaEndpoints.ListAllImages),
        Param(JsonFields.AiLimit, limit)
    ];

    public static List<RequestDictionaryModel> ContribsParams(string user, int limit = 3) =>
    [
        .. QueryParams(WikimediaEndpoints.ActionQuery),
        Param(JsonFields.List, WikimediaEndpoints.ListUserContribs),
        Param(JsonFields.UcUser, user),
        Param(JsonFields.UcLimit, limit)
    ];

    public static List<RequestDictionaryModel> ExtractParams(string title) =>
    [
        .. QueryParams(WikimediaEndpoints.ActionQuery),
        .. Titles(title),
        Param(JsonFields.Prop, WikimediaEndpoints.PropExtracts),
        Param(JsonFields.ExIntro, WikimediaEndpoints.FlagEnabled),
        Param(JsonFields.ExPlaintext, WikimediaEndpoints.FlagEnabled)
    ];

    public static List<RequestDictionaryModel> LogEventsParams(int limit = 3) =>
    [
        .. QueryParams(WikimediaEndpoints.ActionQuery),
        Param(JsonFields.List, WikimediaEndpoints.ListLogEvents),
        Param(JsonFields.LeLimit, limit)
    ];

    public static List<RequestDictionaryModel> GeneratorParams(string term, int limit = 2) =>
    [
        .. QueryParams(WikimediaEndpoints.ActionQuery),
        Param(JsonFields.Generator, WikimediaEndpoints.GeneratorSearchValue),
        Param(JsonFields.GsrSearch, term),
        Param(JsonFields.GsrLimit, limit),
        Param(JsonFields.Prop, WikimediaEndpoints.PropInfo)
    ];

    public static List<RequestDictionaryModel> QueryWithParam(string key, object value) =>
    [
        .. QueryParams(WikimediaEndpoints.ActionQuery),
        Param(key, value)
    ];

    public static List<RequestDictionaryModel> EntityParams(string ids, string props = "labels|claims") =>
    [
        .. QueryParams(WikimediaEndpoints.ActionGetEntities),
        Param(JsonFields.Ids, ids),
        Param(JsonFields.Props, props),
        Param(JsonFields.Languages, WikidataLabelLanguage)
    ];

    public static List<RequestDictionaryModel> EntitySearchParams(string term, int limit = 5) =>
    [
        .. QueryParams(WikimediaEndpoints.ActionSearchEntities),
        .. SearchTerm(term),
        .. Language(WikidataLabelLanguage),
        Param(JsonFields.Limit, limit)
    ];

    public static List<RequestDictionaryModel> ClaimsParams(string entity, string property) =>
    [
        .. QueryParams(WikimediaEndpoints.ActionGetClaims),
        Param(JsonFields.Entity, entity),
        Param(JsonFields.Property, property)
    ];
}