using System.Diagnostics;
using System.Net;
using Core.Config;
using Core.Helpers;
using Core.Models.Wikimedia;
using FluentAssertions;
using static Api.Wikimedia.Helpers.WikimediaParamHelper;

namespace Api.Wikimedia.Wikidata;

[TestFixture]
[AllureNUnit]
[NonParallelizable]
[Category("Wikidata")]
public class WikidataStatisticsTests : WikidataRequestHelper
{
    [Test]
    [Category("HealthCheck")]
    [Description("14.1 Status code is 200 for siprop=statistics (OB §14)")]
    public async Task WikidataStatistics_ReturnsOk()
    {
        var response = await Get<SiteinfoModelResponse>(WikimediaEndpoints.Api, StatisticsParams());

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
    }

    [Test]
    [Category("Smoke")]
    [Description("14.2 Wikidata article count is positive (OB §14)")]
    public async Task WikidataStatistics_ArticlesPositive()
    {
        var response = await Get<SiteinfoModelResponse>(WikimediaEndpoints.Api, StatisticsParams());

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Query.Statistics.Articles.Should().BePositive();
        response.Data.Query.Statistics.Edits.Should().BePositive();
    }

    [Test]
    [Category("Regression")]
    [Description("14.3 Pages >= articles invariant (OB §14)")]
    public async Task WikidataStatistics_PagesAtLeastArticles()
    {
        var response = await Get<SiteinfoModelResponse>(WikimediaEndpoints.Api, StatisticsParams());

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        var stats = response.Data!.Query.Statistics;
        stats.Pages.Should().BeGreaterThanOrEqualTo(stats.Articles);
        stats.Users.Should().BeGreaterThanOrEqualTo(stats.Activeusers);
    }

    [Test]
    [Category("Performance")]
    [Description("14.4 Response time < 5 seconds")]
    public async Task WikidataStatistics_ResponseTimeIsAcceptable()
    {
        var stopwatch = Stopwatch.StartNew();
        var response = await Get<SiteinfoModelResponse>(WikimediaEndpoints.Api, StatisticsParams());
        stopwatch.Stop();

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        AssertHelper.ShouldBeWithinResponseBudget(stopwatch.ElapsedMilliseconds);
    }
}