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
public class SearchTests : WikipediaRequestHelper
{
    private static IEnumerable<TestCaseData> PositiveTermCases()
    {
        foreach (var term in PositiveSearchTerms)
        {
            yield return new TestCaseData(term).SetName($"Search_ReturnsHits({term})");
        }
    }

    [Test]
    [Category("HealthCheck")]
    [Description("3.1 Status code is 200")]
    public async Task Search_ReturnsOk()
    {
        var response = await Get<SearchModelResponse>(
            WikimediaEndpoints.Api,
            SearchParams(WikipediaSearchTerm));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
    }

    [Test]
    [Category("Smoke")]
    [Description("3.2 Search returns non-empty results with totalhits > 0 (OB §3)")]
    public async Task Search_ReturnsNonEmptyResults()
    {
        var response = await Get<SearchModelResponse>(
            WikimediaEndpoints.Api,
            SearchParams(WikipediaSearchTerm));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Query.SearchInfo.TotalHits.Should().BePositive();
        response.Data.Query.Search.Should().NotBeEmpty();
        response.Data.Query.Search.Should().OnlyContain(result => !string.IsNullOrWhiteSpace(result.Title));
    }

    [Test]
    [Category("Smoke")]
    [TestCaseSource(nameof(PositiveTermCases))]
    [Description("3.3 Known terms return positive hit counts (OB §23 data rows)")]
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
    [Description("3.4 Nonexistent term returns zero hits without an error (OB §23)")]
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
    [Category("Negative")]
    [Description("3.5 Non-integer srlimit returns badinteger (OB §22)")]
    public async Task Search_BadSrlimit_ReturnsBadInteger()
    {
        var response = await Get<ApiErrorModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. QueryParams(WikimediaEndpoints.ActionQuery),
                .. SearchList(),
                .. Search(WikipediaSearchTerm),
                Param(JsonFields.SrLimit, BadIntegerValue)
            ]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Error.Code.Should().Be(ErrorBadInteger);
        response.Data.Error.Info.Should().Contain(JsonFields.SrLimit);
    }

    [Test]
    [Category("Performance")]
    [Description("3.6 Response time < 5 seconds")]
    public async Task Search_ResponseTimeIsAcceptable()
    {
        var stopwatch = Stopwatch.StartNew();
        var response = await Get<SearchModelResponse>(
            WikimediaEndpoints.Api,
            SearchParams(WikipediaSearchTerm));
        stopwatch.Stop();

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        AssertHelper.ShouldBeWithinResponseBudget(stopwatch.ElapsedMilliseconds);
    }
}