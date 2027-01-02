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
public class ParseTests : WikipediaRequestHelper
{
    private static IEnumerable<TestCaseData> ParseableTitleCases()
    {
        foreach (var title in WikimediaEndpoints.DataDrivenWikiTitles)
        {
            yield return new TestCaseData(title).SetName($"Parse_ReturnsNonEmptyWikitext({title})");
        }
    }

    [Test]
    [Category("HealthCheck")]
    [Description("15.1 Status code is 200 for action=parse (OB §15)")]
    public async Task Parse_ReturnsOk()
    {
        var response = await Get<ParseModelResponse>(
            WikimediaEndpoints.Api,
            ParseParams(ParseTitle));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
    }

    [Test]
    [Category("Smoke")]
    [Description("15.2 Parse echoes the requested title (OB §15)")]
    public async Task Parse_ReturnsRequestedTitle()
    {
        var response = await Get<ParseModelResponse>(
            WikimediaEndpoints.Api,
            ParseParams(ParseTitle));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Parse.Title.Should().Be(ParseTitle);
        response.Data.Parse.PageId.Should().BePositive();
    }

    [Test]
    [Category("Smoke")]
    [TestCaseSource(nameof(ParseableTitleCases))]
    [Description("15.3 Existing pages parse to non-empty wikitext (OB §15/§23)")]
    public async Task Parse_ReturnsNonEmptyWikitext(string title)
    {
        var response = await Get<ParseModelResponse>(
            WikimediaEndpoints.Api,
            ParseParams(title));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Parse.Wikitext.Content.Should().NotBeNullOrWhiteSpace();
    }

    [Test]
    [Category("Negative")]
    [Description("15.4 Missing page returns missingtitle (OB §15)")]
    public async Task Parse_MissingPage_ReturnsMissingTitle()
    {
        var response = await Get<ApiErrorModelResponse>(
            WikimediaEndpoints.Api,
            ParseParams(WikimediaEndpoints.MissingWikiPageTitle));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Error.Code.Should().Be(ErrorMissingTitle);
        response.Data.Error.Info.Should().Contain("doesn't exist");
    }

    [Test]
    [Category("Performance")]
    [Description("15.5 Response time < 5 seconds")]
    public async Task Parse_ResponseTimeIsAcceptable()
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var response = await Get<ParseModelResponse>(
            WikimediaEndpoints.Api,
            ParseParams(ParseTitle));
        stopwatch.Stop();

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        AssertHelper.ShouldBeWithinResponseBudget(stopwatch.ElapsedMilliseconds);
    }
}