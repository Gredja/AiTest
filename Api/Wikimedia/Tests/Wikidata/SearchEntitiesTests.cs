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
public class SearchEntitiesTests : WikidataRequestHelper
{
    private static IEnumerable<TestCaseData> TermCases()
    {
        foreach (var term in PositiveEntitySearchTerms)
        {
            yield return new TestCaseData(term).SetName($"SearchEntities_ReturnsResults({term})");
        }
    }

    [Test]
    [Category("HealthCheck")]
    [Description("24.1 Status code is 200 for wbsearchentities (OB §24)")]
    public async Task SearchEntities_ReturnsOk()
    {
        var response = await Get<SearchEntitiesModelResponse>(
            WikimediaEndpoints.Api,
            EntitySearchParams(WikidataSearchTerm));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
    }

    [Test]
    [Category("Smoke")]
    [TestCaseSource(nameof(TermCases))]
    [Description("24.2 Known terms return non-empty results (OB §24/§26 data rows)")]
    public async Task SearchEntities_ReturnsResults(string term)
    {
        var response = await Get<SearchEntitiesModelResponse>(
            WikimediaEndpoints.Api,
            EntitySearchParams(term));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Search.Should().NotBeEmpty($"term '{term}' must match entities");
        response.Data.Search.Should().OnlyContain(result => !string.IsNullOrWhiteSpace(result.Id));
    }

    [Test]
    [Category("Regression")]
    [Description("24.3 Nonexistent term returns empty array without an error (OB §24)")]
    public async Task SearchEntities_NonexistentTermReturnsEmpty()
    {
        var response = await Get<SearchEntitiesModelResponse>(
            WikimediaEndpoints.Api,
            EntitySearchParams(NoResultsTerm));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Search.Should().BeEmpty();
        response.Data.SearchInfo.Search.Should().Be(NoResultsTerm);
    }

    [Test]
    [Category("Regression")]
    [Description("24.4 Result labels echo the search term context (OB §24)")]
    public async Task SearchEntities_ResultsHaveLabels()
    {
        var response = await Get<SearchEntitiesModelResponse>(
            WikimediaEndpoints.Api,
            EntitySearchParams(WikidataSearchTerm));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Search.Should().OnlyContain(result =>
            !string.IsNullOrWhiteSpace(result.Label) && !string.IsNullOrWhiteSpace(result.Title));
    }

    [Test]
    [Category("Negative")]
    [Description("24.5 Missing language parameter returns missingparam (OB §24)")]
    public async Task SearchEntities_MissingLanguage_ReturnsMissingParam()
    {
        var response = await Get<ApiErrorModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. QueryParams(WikimediaEndpoints.ActionSearchEntities),
                .. SearchTerm(WikidataSearchTerm)
            ]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Error.Code.Should().Be(ErrorMissingParam);
        response.Data.Error.Info.Should().Contain(JsonFields.Language);
    }

    [Test]
    [Category("Performance")]
    [Description("24.6 Response time < 5 seconds")]
    public async Task SearchEntities_ResponseTimeIsAcceptable()
    {
        var stopwatch = Stopwatch.StartNew();
        var response = await Get<SearchEntitiesModelResponse>(
            WikimediaEndpoints.Api,
            EntitySearchParams(WikidataSearchTerm));
        stopwatch.Stop();

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        AssertHelper.ShouldBeWithinResponseBudget(stopwatch.ElapsedMilliseconds);
    }
}