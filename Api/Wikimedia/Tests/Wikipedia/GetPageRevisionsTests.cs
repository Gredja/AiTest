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
public class GetPageRevisionsTests : WikipediaRequestHelper
{
    private static IEnumerable<TestCaseData> ExistingTitleCases()
    {
        foreach (var title in WikimediaEndpoints.DataDrivenWikiTitles)
        {
            yield return new TestCaseData(title).SetName($"GetPageRevisions_ReturnsRevisions({title})");
        }
    }

    [Test]
    [Category("HealthCheck")]
    [Description("2.1 Status code is 200 for existing page")]
    public async Task GetPageRevisions_ReturnsOk()
    {
        var response = await Get<RevisionsModelResponse>(
            WikimediaEndpoints.Api,
            RevisionsParams(WikimediaEndpoints.ExistingWikiPageTitle));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
    }

    [Test]
    [Category("Smoke")]
    [Description("2.2 Existing page returns non-empty revisions with positive revid (OB §2)")]
    public async Task GetPageRevisions_ReturnsNonEmptyRevisions()
    {
        var response = await Get<RevisionsModelResponse>(
            WikimediaEndpoints.Api,
            RevisionsParams(WikimediaEndpoints.ExistingWikiPageTitle));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        var page = response.Data!.Query.Pages.Values.Single();
        page.Title.Should().Be(WikimediaEndpoints.ExistingWikiPageTitle);
        page.Missing.Should().BeNull();
        page.Revisions.Should().NotBeEmpty();
        page.Revisions[0].Revid.Should().BePositive();
        page.Revisions[0].Slots.Main.Content.Should().NotBeNull();
    }

    [Test]
    [Category("Smoke")]
    [TestCaseSource(nameof(ExistingTitleCases))]
    [Description("2.6 Eight known titles return revisions with content (OB §23 data rows)")]
    public async Task GetPageRevisions_ReturnsRevisions(string title)
    {
        var response = await Get<RevisionsModelResponse>(
            WikimediaEndpoints.Api,
            RevisionsParams(title));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        var page = response.Data!.Query.Pages.Values.Single();
        page.Missing.Should().BeNull($"title '{title}' must exist (OB §23)");
        page.Revisions.Should().NotBeEmpty();
        page.Revisions[0].Revid.Should().BePositive();
    }

    [Test]
    [Category("Regression")]
    [Description("2.3 Missing page is marked missing, not an HTTP error (OB §2 negative)")]
    public async Task GetPageRevisions_MissingPageHasMissingMarker()
    {
        var response = await Get<RevisionsModelResponse>(
            WikimediaEndpoints.Api,
            RevisionsParams(WikimediaEndpoints.MissingWikiPageTitle));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        var page = response.Data!.Query.Pages.Values.Single();
        page.Title.Should().Be(WikimediaEndpoints.MissingWikiPageTitle);
        page.Missing.Should().NotBeNull();
        page.Revisions.Should().BeNull();
    }

    [Test]
    [Category("Regression")]
    [Description("2.7 rvdir=newer returns the oldest revisions first (OB §2 data row)")]
    public async Task GetPageRevisions_RvdirNewerReturnsOldestFirst()
    {
        var response = await Get<RevisionsModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. RevisionsParams(WikimediaEndpoints.ExistingWikiPageTitle),
                Param(JsonFields.RvDir, WikimediaEndpoints.RvDirNewer),
                Param(JsonFields.RvLimit, 2)
            ]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        var revisions = response.Data!.Query.Pages.Values.Single().Revisions;
        revisions.Should().HaveCount(2);
        revisions[0].Revid.Should().BeLessThan(revisions[1].Revid);
    }

    [Test]
    [Category("Regression")]
    [Description("2.8 rvlimit=0 warns but still returns revisions (OB §22 warning class)")]
    public async Task GetPageRevisions_RvlimitZeroWarnsAndReturns()
    {
        var response = await Get<RevisionsModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. RevisionsParams(WikimediaEndpoints.ExistingWikiPageTitle),
                Param(JsonFields.RvLimit, 0)
            ]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Content.Should().Contain("warnings", "rvlimit=0 must produce a warning, not an error");
        response.Data!.Query.Pages.Values.Single().Revisions.Should().NotBeEmpty();
    }
}