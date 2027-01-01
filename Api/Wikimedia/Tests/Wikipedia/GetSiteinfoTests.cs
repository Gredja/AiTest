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
public class GetSiteinfoTests : WikipediaRequestHelper
{
    [Test]
    [Category("HealthCheck")]
    [Description("1.1 Status code is 200")]
    public async Task GetSiteinfo_ReturnsOk()
    {
        var response = await Get<SiteinfoModelResponse>(
            WikimediaEndpoints.Api,
            [.. QueryParams(WikimediaEndpoints.ActionQuery), .. Meta(WikimediaEndpoints.MetaSiteinfo)]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
    }

    [Test]
    [Category("Smoke")]
    [Description("1.2 Sitename is Wikipedia (OB §1)")]
    public async Task GetSiteinfo_ReturnsExpectedSitename()
    {
        var response = await Get<SiteinfoModelResponse>(
            WikimediaEndpoints.Api,
            [.. QueryParams(WikimediaEndpoints.ActionQuery), .. Meta(WikimediaEndpoints.MetaSiteinfo)]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Query.General.Sitename.Should().Be(WikipediaSitename);
    }

    [Test]
    [Category("Regression")]
    [Description("1.3 Generator starts with MediaWiki prefix (OB §1)")]
    public async Task GetSiteinfo_GeneratorStartsWithPrefix()
    {
        var response = await Get<SiteinfoModelResponse>(
            WikimediaEndpoints.Api,
            [.. QueryParams(WikimediaEndpoints.ActionQuery), .. Meta(WikimediaEndpoints.MetaSiteinfo)]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Query.General.Generator.Should().StartWith(GeneratorPrefix);
        response.Data.Query.General.Lang.Should().NotBeNullOrWhiteSpace();
    }

    [Test]
    [Category("Smoke")]
    [Description("1.4 Content-Type is application/json")]
    public async Task GetSiteinfo_ContentTypeIsJson()
    {
        var response = await Get<SiteinfoModelResponse>(
            WikimediaEndpoints.Api,
            [.. QueryParams(WikimediaEndpoints.ActionQuery), .. Meta(WikimediaEndpoints.MetaSiteinfo)]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.ContentType.Should().Contain(AssertHelper.JsonContentType);
    }

    [Test]
    [Category("Performance")]
    [Description("1.5 Response time < 5 seconds")]
    public async Task GetSiteinfo_ResponseTimeIsAcceptable()
    {
        var stopwatch = Stopwatch.StartNew();
        var response = await Get<SiteinfoModelResponse>(
            WikimediaEndpoints.Api,
            [.. QueryParams(WikimediaEndpoints.ActionQuery), .. Meta(WikimediaEndpoints.MetaSiteinfo)]);
        stopwatch.Stop();

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        AssertHelper.ShouldBeWithinResponseBudget(stopwatch.ElapsedMilliseconds);
    }
}
