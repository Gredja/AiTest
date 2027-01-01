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
public class GetStatisticsTests : WikipediaRequestHelper
{
    [Test]
    [Category("HealthCheck")]
    [Description("14.1 Status code is 200 for siprop=statistics (OB §14)")]
    public async Task GetStatistics_ReturnsOk()
    {
        var response = await Get<SiteinfoModelResponse>(WikimediaEndpoints.Api, StatisticsParams());

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
    }

    [Test]
    [Category("Smoke")]
    [Description("14.2 Articles count is positive (OB §14)")]
    public async Task GetStatistics_ArticlesPositive()
    {
        var response = await Get<SiteinfoModelResponse>(WikimediaEndpoints.Api, StatisticsParams());

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Query.Statistics.Articles.Should().BePositive();
    }

    [Test]
    [Category("Regression")]
    [Description("14.3 Pages >= articles invariant (OB §14)")]
    public async Task GetStatistics_PagesAtLeastArticles()
    {
        var response = await Get<SiteinfoModelResponse>(WikimediaEndpoints.Api, StatisticsParams());

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        var stats = response.Data!.Query.Statistics;
        stats.Pages.Should().BeGreaterThanOrEqualTo(stats.Articles);
    }

    [Test]
    [Category("Regression")]
    [Description("14.4 Users >= activeusers invariant (OB §14)")]
    public async Task GetStatistics_UsersAtLeastActiveUsers()
    {
        var response = await Get<SiteinfoModelResponse>(WikimediaEndpoints.Api, StatisticsParams());

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        var stats = response.Data!.Query.Statistics;
        stats.Users.Should().BeGreaterThanOrEqualTo(stats.Activeusers);
        stats.Edits.Should().BePositive();
    }

    [Test]
    [Category("Performance")]
    [Description("14.5 Response time < 5 seconds")]
    public async Task GetStatistics_ResponseTimeIsAcceptable()
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var response = await Get<SiteinfoModelResponse>(WikimediaEndpoints.Api, StatisticsParams());
        stopwatch.Stop();

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        AssertHelper.ShouldBeWithinResponseBudget(stopwatch.ElapsedMilliseconds);
    }
}