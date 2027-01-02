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
public class RandomTests : WikipediaRequestHelper
{
    [Test]
    [Category("HealthCheck")]
    [Description("21.1 Status code is 200 for list=random (OB §21)")]
    public async Task Random_ReturnsOk()
    {
        var response = await Get<RandomModelResponse>(WikimediaEndpoints.Api, RandomParams());

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
    }

    [Test]
    [Category("Smoke")]
    [Description("21.2 Random returns the requested number of main-namespace pages (OB §21)")]
    public async Task Random_ReturnsRequestedCount()
    {
        var response = await Get<RandomModelResponse>(WikimediaEndpoints.Api, RandomParams());

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Query.Random.Should().HaveCount(3);
    }

    [Test]
    [Category("Smoke")]
    [Description("21.4 rnlimit=5 returns exactly five random pages (probe 2026-12-31)")]
    public async Task Random_RnLimitFiveReturnsFive()
    {
        var response = await Get<RandomModelResponse>(WikimediaEndpoints.Api, RandomParams(5));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Query.Random.Should().HaveCount(5);
    }

    [Test]
    [Category("Regression")]
    [Description("21.3 Random pages are in namespace 0 with positive ids (OB §21)")]
    public async Task Random_PagesAreMainNamespace()
    {
        var response = await Get<RandomModelResponse>(WikimediaEndpoints.Api, RandomParams());

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Query.Random.Should().OnlyContain(page => page.Namespace == 0 && page.Id > 0);
    }
}