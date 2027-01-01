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
public class ExtractsTests : WikipediaRequestHelper
{
    [Test]
    [Category("HealthCheck")]
    [Description("21.1 Status code is 200 for prop=extracts (OB §21)")]
    public async Task Extracts_ReturnsOk()
    {
        var response = await Get<ExtractsModelResponse>(
            WikimediaEndpoints.Api,
            ExtractParams(ParseTitle));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
    }

    [Test]
    [Category("Smoke")]
    [Description("21.2 Extract field is present as a string (may be empty) (OB §21)")]
    public async Task Extracts_HasExtractField()
    {
        var response = await Get<ExtractsModelResponse>(
            WikimediaEndpoints.Api,
            ExtractParams(ParseTitle));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        var page = response.Data!.Query.Pages.Values.Single();
        page.Extract.Should().NotBeNull();
        page.Title.Should().Be(ParseTitle);
    }
    [Test]
    [Category("Performance")]
    [Description("21.3 Response time < 5 seconds")]
    public async Task Extracts_ResponseTimeIsAcceptable()
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var response = await Get<ExtractsModelResponse>(
            WikimediaEndpoints.Api,
            ExtractParams(ParseTitle));
        stopwatch.Stop();

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        AssertHelper.ShouldBeWithinResponseBudget(stopwatch.ElapsedMilliseconds);
    }
}