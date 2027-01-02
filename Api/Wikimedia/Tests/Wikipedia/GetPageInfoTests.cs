using System.Net;
using Core.Config;
using Core.Helpers;
using Core.Models.Wikimedia;
using FluentAssertions;
using static Api.Wikimedia.Helpers.WikimediaParamHelper;

namespace Api.Wikimedia.Wikipedia;

[TestFixture]
[AllureNUnit]
[NonParallelizable]
[Category("Wikipedia")]
public class GetPageInfoTests : WikipediaRequestHelper
{
    private static IEnumerable<TestCaseData> ExistingTitleCases()
    {
        foreach (var title in WikimediaEndpoints.DataDrivenWikiTitles)
        {
            yield return new TestCaseData(title).SetName($"GetPageInfo_ReturnsPositivePageId({title})");
        }
    }

    [Test]
    [Category("HealthCheck")]
    [Description("12.1 Status code is 200 for prop=info (OB §12)")]
    public async Task GetPageInfo_ReturnsOk()
    {
        var response = await Get<PageInfoModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. QueryParams(WikimediaEndpoints.ActionQuery),
                .. Titles(WikimediaEndpoints.ExistingWikiPageTitle),
                Param(JsonFields.Prop, WikimediaEndpoints.PropInfo)
            ]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
    }

    [Test]
    [Category("Smoke")]
    [Description("12.2 Existing page exposes contentmodel wikitext (OB §12)")]
    public async Task GetPageInfo_ReturnsWikitextContentModel()
    {
        var response = await Get<PageInfoModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. QueryParams(WikimediaEndpoints.ActionQuery),
                .. Titles(WikimediaEndpoints.ExistingWikiPageTitle),
                Param(JsonFields.Prop, WikimediaEndpoints.PropInfo)
            ]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        var page = response.Data!.Query.Pages.Values.Single();
        page.Contentmodel.Should().Be("wikitext");
        page.Pagelanguage.Should().NotBeNullOrWhiteSpace();
    }

    [Test]
    [Category("Regression")]
    [Description("12.3 Touched timestamp parses as ISO 8601 (OB §12)")]
    public async Task GetPageInfo_TouchedIsIso8601()
    {
        var response = await Get<PageInfoModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. QueryParams(WikimediaEndpoints.ActionQuery),
                .. Titles(WikimediaEndpoints.ExistingWikiPageTitle),
                Param(JsonFields.Prop, WikimediaEndpoints.PropInfo)
            ]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        var page = response.Data!.Query.Pages.Values.Single();
        DateTime.TryParse(page.Touched, out var touched).Should().BeTrue($"touched must be ISO 8601, got '{page.Touched}'");
        touched.Should().BeBefore(DateTime.UtcNow.AddDays(1));
    }

    [Test]
    [Category("Smoke")]
    [TestCaseSource(nameof(ExistingTitleCases))]
    [Description("12.4 Existing titles return positive pageid (OB §23 data rows)")]
    public async Task GetPageInfo_ReturnsPositivePageId(string title)
    {
        var response = await Get<PageInfoModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. QueryParams(WikimediaEndpoints.ActionQuery),
                .. Titles(title),
                Param(JsonFields.Prop, WikimediaEndpoints.PropInfo)
            ]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        var page = response.Data!.Query.Pages.Values.Single();
        page.Missing.Should().BeNull();
        page.PageId.Should().BePositive();
        page.Title.Should().Be(title);
    }

    [Test]
    [Category("Negative")]
    [Description("12.5 Missing page carries the missing marker (OB §12/§2 convention)")]
    public async Task GetPageInfo_MissingPageHasMarker()
    {
        var response = await Get<PageInfoModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. QueryParams(WikimediaEndpoints.ActionQuery),
                .. Titles(WikimediaEndpoints.MissingWikiPageTitle),
                Param(JsonFields.Prop, WikimediaEndpoints.PropInfo)
            ]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        var page = response.Data!.Query.Pages.Values.Single();
        page.Missing.Should().NotBeNull();
    }

    [Test]
    [Category("Performance")]
    [Description("12.6 Response time < 5 seconds")]
    public async Task GetPageInfo_ResponseTimeIsAcceptable()
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var response = await Get<PageInfoModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. QueryParams(WikimediaEndpoints.ActionQuery),
                .. Titles(WikimediaEndpoints.ExistingWikiPageTitle),
                Param(JsonFields.Prop, WikimediaEndpoints.PropInfo)
            ]);
        stopwatch.Stop();

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        AssertHelper.ShouldBeWithinResponseBudget(stopwatch.ElapsedMilliseconds);
    }
}