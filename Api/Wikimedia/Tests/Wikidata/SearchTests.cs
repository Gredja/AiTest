using System.Diagnostics;
using System.Net;
using Core.Config;
using Core.Helpers;
using Core.Models.Wikimedia;
using FluentAssertions;
using static Api.Wikimedia.Helpers.WikimediaTestData;
using static Api.Wikimedia.Helpers.WikimediaParamHelper;

namespace Api.Wikimedia.Wikidata;

[TestFixture]
[AllureNUnit]
[NonParallelizable]
[Category("Wikidata")]
public class SearchTests : WikidataRequestHelper
{
    private static IEnumerable<TestCaseData> TermCases()
    {
        foreach (var term in new[] { "Wikipedia", "Athens", "sandbox" })
        {
            yield return new TestCaseData(term).SetName($"Search_ReturnsHits({term})");
        }
    }

    [Test]
    [Category("HealthCheck")]
    [Description("9.1 Status code is 200")]
    public async Task Search_ReturnsOk()
    {
        var response = await Get<SearchModelResponse>(
            WikimediaEndpoints.Api,
            SearchParams(WikidataSearchTerm));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
    }

    [Test]
    [Category("Smoke")]
    [Description("9.2 Search returns non-empty results with totalhits > 0 (OB §9)")]
    public async Task Search_ReturnsNonEmptyResults()
    {
        var response = await Get<SearchModelResponse>(
            WikimediaEndpoints.Api,
            SearchParams(WikidataSearchTerm));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Query.SearchInfo.TotalHits.Should().BePositive();
        response.Data.Query.Search.Should().NotBeEmpty();
        response.Data.Query.Search.Should().OnlyContain(result => !string.IsNullOrWhiteSpace(result.Title));
    }

    [Test]
    [Category("Smoke")]
    [TestCaseSource(nameof(TermCases))]
    [Description("9.3 Known terms return positive hit counts (OB §26 data rows)")]
    public async Task Search_ReturnsHits(string term)
    {
        var response = await Get<SearchModelResponse>(
            WikimediaEndpoints.Api,
            SearchParams(term));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Query.SearchInfo.TotalHits.Should().BePositive($"term '{term}' must have hits");
    }

    [Test]
    [Category("Regression")]
    [Description("9.4 Nonexistent term returns zero hits without an error (OB §26)")]
    public async Task Search_NonexistentTermReturnsZeroHits()
    {
        var response = await Get<SearchModelResponse>(
            WikimediaEndpoints.Api,
            SearchParams(NoResultsTerm));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Query.SearchInfo.TotalHits.Should().Be(0);
        response.Data.Query.Search.Should().BeEmpty();
    }

    [Test]
    [Category("Performance")]
    [Description("9.5 Response time < 5 seconds")]
    public async Task Search_ResponseTimeIsAcceptable()
    {
        var stopwatch = Stopwatch.StartNew();
        var response = await Get<SearchModelResponse>(
            WikimediaEndpoints.Api,
            SearchParams(WikidataSearchTerm));
        stopwatch.Stop();

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        AssertHelper.ShouldBeWithinResponseBudget(stopwatch.ElapsedMilliseconds);
    }
}