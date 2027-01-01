using System.Diagnostics;
using System.Net;
using Core.Config;
using Core.Helpers;
using Core.Models.Wikimedia;
using FluentAssertions;
using static Api.Wikimedia.Helpers.WikimediaTestData;
using static Api.Wikimedia.Helpers.WikimediaParamHelper;

namespace Api.Wikimedia.Wikipedia;

[TestFixture]
[AllureNUnit]
[NonParallelizable]
[Category("Wikipedia")]
public class ExpansionSmokeTests : WikipediaRequestHelper
{
    [Test]
    [Category("Performance")]
    [Description("16.6 list=users response time < 5 seconds")]
    public async Task ListUsers_ResponseTimeIsAcceptable()
    {
        var stopwatch = Stopwatch.StartNew();
        var response = await Get<UsersModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. QueryParams(WikimediaEndpoints.ActionQuery),
                Param(JsonFields.List, WikimediaEndpoints.ListUsers),
                Param(JsonFields.UsUsers, ExistingUser)
            ]);
        stopwatch.Stop();

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        AssertHelper.ShouldBeWithinResponseBudget(stopwatch.ElapsedMilliseconds);
    }

    [Test]
    [Category("Performance")]
    [Description("18.5 list=recentchanges response time < 5 seconds")]
    public async Task RecentChanges_ResponseTimeIsAcceptable()
    {
        var stopwatch = Stopwatch.StartNew();
        var response = await Get<RecentChangesModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. QueryParams(WikimediaEndpoints.ActionQuery),
                Param(JsonFields.List, WikimediaEndpoints.ListRecentChanges),
                Param(JsonFields.RcLimit, 3)
            ]);
        stopwatch.Stop();

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        AssertHelper.ShouldBeWithinResponseBudget(stopwatch.ElapsedMilliseconds);
    }

    [Test]
    [Category("Performance")]
    [Description("19.5 list=categorymembers response time < 5 seconds")]
    public async Task CategoryMembers_ResponseTimeIsAcceptable()
    {
        var stopwatch = Stopwatch.StartNew();
        var response = await Get<CategoryMembersModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. QueryParams(WikimediaEndpoints.ActionQuery),
                Param(JsonFields.List, WikimediaEndpoints.ListCategoryMembers),
                Param(JsonFields.CmTitle, WikimediaEndpoints.CategoryWithMembers),
                Param(JsonFields.CmLimit, 3)
            ]);
        stopwatch.Stop();

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        AssertHelper.ShouldBeWithinResponseBudget(stopwatch.ElapsedMilliseconds);
    }

    [Test]
    [Category("Performance")]
    [Description("20.5 prop=links response time < 5 seconds")]
    public async Task Links_ResponseTimeIsAcceptable()
    {
        var stopwatch = Stopwatch.StartNew();
        var response = await Get<LinksModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. QueryParams(WikimediaEndpoints.ActionQuery),
                .. Titles(WikimediaEndpoints.MainpageTitle),
                Param(JsonFields.Prop, WikimediaEndpoints.PropLinks),
                Param(JsonFields.PlLimit, 5)
            ]);
        stopwatch.Stop();

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        AssertHelper.ShouldBeWithinResponseBudget(stopwatch.ElapsedMilliseconds);
    }

    [Test]
    [Category("Performance")]
    [Description("20.6 prop=langlinks response time < 5 seconds")]
    public async Task LangLinks_ResponseTimeIsAcceptable()
    {
        var stopwatch = Stopwatch.StartNew();
        var response = await Get<LangLinksModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. QueryParams(WikimediaEndpoints.ActionQuery),
                .. Titles(WikimediaEndpoints.MainpageTitle),
                Param(JsonFields.Prop, WikimediaEndpoints.PropLanglinks),
                Param(JsonFields.LlLimit, 3)
            ]);
        stopwatch.Stop();

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        AssertHelper.ShouldBeWithinResponseBudget(stopwatch.ElapsedMilliseconds);
    }

    [Test]
    [Category("Performance")]
    [Description("21.5 list=random response time < 5 seconds")]
    public async Task Random_ResponseTimeIsAcceptable()
    {
        var stopwatch = Stopwatch.StartNew();
        var response = await Get<RandomModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. QueryParams(WikimediaEndpoints.ActionQuery),
                Param(JsonFields.List, WikimediaEndpoints.ListRandom),
                Param(JsonFields.RnNamespace, WikimediaEndpoints.MainNamespace),
                Param(JsonFields.RnLimit, 3)
            ]);
        stopwatch.Stop();

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        AssertHelper.ShouldBeWithinResponseBudget(stopwatch.ElapsedMilliseconds);
    }

    [Test]
    [Category("Performance")]
    [Description("21.6 list=allimages response time < 5 seconds")]
    public async Task AllImages_ResponseTimeIsAcceptable()
    {
        var stopwatch = Stopwatch.StartNew();
        var response = await Get<AllImagesModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. QueryParams(WikimediaEndpoints.ActionQuery),
                Param(JsonFields.List, WikimediaEndpoints.ListAllImages),
                Param(JsonFields.AiLimit, 3)
            ]);
        stopwatch.Stop();

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        AssertHelper.ShouldBeWithinResponseBudget(stopwatch.ElapsedMilliseconds);
    }

    [Test]
    [Category("Performance")]
    [Description("21.7 list=logevents response time < 5 seconds")]
    public async Task LogEvents_ResponseTimeIsAcceptable()
    {
        var stopwatch = Stopwatch.StartNew();
        var response = await Get<LogEventsModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. QueryParams(WikimediaEndpoints.ActionQuery),
                Param(JsonFields.List, WikimediaEndpoints.ListLogEvents),
                Param(JsonFields.LeLimit, 3)
            ]);
        stopwatch.Stop();

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        AssertHelper.ShouldBeWithinResponseBudget(stopwatch.ElapsedMilliseconds);
    }

    [Test]
    [Category("Smoke")]
    [Description("2.9 prop=revisions content-type is application/json")]
    public async Task Revisions_ContentTypeIsJson()
    {
        var response = await Get<RevisionsModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. QueryParams(WikimediaEndpoints.ActionQuery),
                .. Titles(WikimediaEndpoints.ExistingWikiPageTitle),
                .. Revisions()
            ]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.ContentType.Should().Contain(AssertHelper.JsonContentType);
    }

    [Test]
    [Category("Smoke")]
    [Description("14.6 statistics content-type is application/json")]
    public async Task Statistics_ContentTypeIsJson()
    {
        var response = await Get<SiteinfoModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. QueryParams(WikimediaEndpoints.ActionQuery),
                .. Meta(WikimediaEndpoints.MetaSiteinfo),
                Param(JsonFields.Siprop, WikimediaEndpoints.SipropStatistics)
            ]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.ContentType.Should().Contain(AssertHelper.JsonContentType);
    }

    [Test]
    [Category("Smoke")]
    [Description("15.6 action=parse content-type is application/json")]
    public async Task Parse_ContentTypeIsJson()
    {
        var response = await Get<ParseModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. QueryParams(WikimediaEndpoints.ActionParse),
                Param(JsonFields.Page, ParseTitle),
                Param(JsonFields.Prop, WikimediaEndpoints.PropWikitext)
            ]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.ContentType.Should().Contain(AssertHelper.JsonContentType);
    }

    [Test]
    [Category("Smoke")]
    [Description("21.8 rnlimit=1 returns exactly one random page (probe-backed count contract)")]
    public async Task Random_RnLimitOneReturnsSingle()
    {
        var response = await Get<RandomModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. QueryParams(WikimediaEndpoints.ActionQuery),
                Param(JsonFields.List, WikimediaEndpoints.ListRandom),
                Param(JsonFields.RnNamespace, WikimediaEndpoints.MainNamespace),
                Param(JsonFields.RnLimit, 1)
            ]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Query.Random.Should().HaveCount(1);
    }

    [Test]
    [Category("Performance")]
    [Description("21.9 generator=search response time < 5 seconds")]
    public async Task GeneratorSearch_ResponseTimeIsAcceptable()
    {
        var stopwatch = Stopwatch.StartNew();
        var response = await Get<PageInfoModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. QueryParams(WikimediaEndpoints.ActionQuery),
                Param(JsonFields.Generator, WikimediaEndpoints.GeneratorSearchValue),
                Param(JsonFields.GsrSearch, WikimediaEndpoints.SearchSandboxTerm),
                Param(JsonFields.GsrLimit, 2),
                Param(JsonFields.Prop, WikimediaEndpoints.PropInfo)
            ]);
        stopwatch.Stop();

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        AssertHelper.ShouldBeWithinResponseBudget(stopwatch.ElapsedMilliseconds);
    }
}