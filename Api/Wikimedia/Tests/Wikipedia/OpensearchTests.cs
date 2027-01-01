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
public class OpensearchTests : WikipediaRequestHelper
{
    private static IEnumerable<TestCaseData> TermCases()
    {
        foreach (var term in OpensearchTerms)
        {
            yield return new TestCaseData(term).SetName($"Opensearch_ReturnsResults({term})");
        }
    }

    [Test]
    [Category("HealthCheck")]
    [Description("17.1 Status code is 200 for action=opensearch (OB §17)")]
    public async Task Opensearch_ReturnsOk()
    {
        var response = await Get<OpensearchModelResponse>(
            WikimediaEndpoints.Api,
            OpenSearchParams("te"));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
    }

    [Test]
    [Category("Smoke")]
    [TestCaseSource(nameof(TermCases))]
    [Description("17.2 Matching terms return non-empty titles (OB §17/§23)")]
    public async Task Opensearch_ReturnsResults(string term)
    {
        var response = await Get<OpensearchModelResponse>(
            WikimediaEndpoints.Api,
            OpenSearchParams(term));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Term.Should().Be(term);
        response.Data.Titles.Should().NotBeEmpty($"term '{term}' must yield titles");
    }

    [Test]
    [Category("Regression")]
    [Description("17.3 Nonexistent term returns empty arrays, not an error (OB §17)")]
    public async Task Opensearch_NonexistentTermReturnsEmptyArrays()
    {
        var response = await Get<OpensearchModelResponse>(
            WikimediaEndpoints.Api,
            OpenSearchParams(NoResultsTerm));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Term.Should().Be(NoResultsTerm);
        response.Data.Titles.Should().BeEmpty();
        response.Data.Urls.Should().BeEmpty();
    }

    [Test]
    [Category("Regression")]
    [Description("17.4 limit=1 returns exactly one title (probe 2026-12-31)")]
    public async Task Opensearch_LimitOneReturnsSingleTitle()
    {
        var response = await Get<OpensearchModelResponse>(
            WikimediaEndpoints.Api,
            OpenSearchParams("te", 1));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Titles.Should().HaveCount(1);
    }

    [Test]
    [Category("Smoke")]
    [Description("17.5 Result urls point at the wiki (OB §17)")]
    public async Task Opensearch_UrlsPointAtWiki()
    {
        var response = await Get<OpensearchModelResponse>(
            WikimediaEndpoints.Api,
            OpenSearchParams("te", 3));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Urls.Should().NotBeEmpty();
        response.Data.Urls.Should().OnlyContain(url =>
            url.StartsWith(WikimediaEndpoints.WikipediaBaseUrl));
    }

    [Test]
    [Category("Performance")]
    [Description("17.6 Response time < 5 seconds")]
    public async Task Opensearch_ResponseTimeIsAcceptable()
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var response = await Get<OpensearchModelResponse>(
            WikimediaEndpoints.Api,
            OpenSearchParams("te"));
        stopwatch.Stop();

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        AssertHelper.ShouldBeWithinResponseBudget(stopwatch.ElapsedMilliseconds);
    }
}