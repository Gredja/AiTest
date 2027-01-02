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
public class PrefixSearchTests : WikipediaRequestHelper
{
    private static IEnumerable<TestCaseData> PrefixCases()
    {
        foreach (var prefix in new[] { "San", "Main", "Bor", "Wikipedia", "Boron" })
        {
            yield return new TestCaseData(prefix).SetName($"PrefixSearch_ReturnsMatches({prefix})");
        }
    }

    [Test]
    [Category("HealthCheck")]
    [Description("21.1 Status code is 200 for list=prefixsearch (OB §21)")]
    public async Task PrefixSearch_ReturnsOk()
    {
        var response = await Get<PrefixSearchModelResponse>(
            WikimediaEndpoints.Api,
            PrefixParams(PrefixSearchPrefix));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
    }

    [Test]
    [Category("Smoke")]
    [TestCaseSource(nameof(PrefixCases))]
    [Description("21.2 Known prefixes return matching titles (OB §21/§23)")]
    public async Task PrefixSearch_ReturnsMatches(string prefix)
    {
        var response = await Get<PrefixSearchModelResponse>(
            WikimediaEndpoints.Api,
            PrefixParams(prefix));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        var results = response.Data!.Query.PrefixSearch;
        results.Should().NotBeEmpty($"prefix '{prefix}' must match at least one page");
        results.Should().Contain(result => result.Title.StartsWith(prefix), "prefixsearch is ranked, not strict — at least one strict prefix match is required (probe 2026-12-31)");
    }

    [Test]
    [Category("Regression")]
    [Description("21.3 Each result has positive pageid (OB §21)")]
    public async Task PrefixSearch_ResultsHavePageIds()
    {
        var response = await Get<PrefixSearchModelResponse>(
            WikimediaEndpoints.Api,
            PrefixParams(PrefixSearchPrefix));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Query.PrefixSearch.Should().OnlyContain(result => result.PageId > 0);
    }

    [Test]
    [Category("Performance")]
    [Description("21.4 Response time < 5 seconds")]
    public async Task PrefixSearch_ResponseTimeIsAcceptable()
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var response = await Get<PrefixSearchModelResponse>(
            WikimediaEndpoints.Api,
            PrefixParams(PrefixSearchPrefix));
        stopwatch.Stop();

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        AssertHelper.ShouldBeWithinResponseBudget(stopwatch.ElapsedMilliseconds);
    }
}