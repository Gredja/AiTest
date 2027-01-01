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
public class GetSiteinfoTests : WikidataRequestHelper
{
    [Test]
    [Category("HealthCheck")]
    [Description("7.1 Status code is 200")]
    public async Task GetSiteinfo_ReturnsOk()
    {
        var response = await Get<SiteinfoModelResponse>(
            WikimediaEndpoints.Api,
            [.. QueryParams(WikimediaEndpoints.ActionQuery), .. Meta(WikimediaEndpoints.MetaSiteinfo)]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
    }

    [Test]
    [Category("Smoke")]
    [Description("7.2 Sitename is Wikidata (OB §7)")]
    public async Task GetSiteinfo_ReturnsExpectedSitename()
    {
        var response = await Get<SiteinfoModelResponse>(
            WikimediaEndpoints.Api,
            [.. QueryParams(WikimediaEndpoints.ActionQuery), .. Meta(WikimediaEndpoints.MetaSiteinfo)]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Query.General.Sitename.Should().Be(WikidataSitename);
    }

    [Test]
    [Category("Regression")]
    [Description("7.3 Generator starts with MediaWiki prefix (OB §7)")]
    public async Task GetSiteinfo_GeneratorStartsWithPrefix()
    {
        var response = await Get<SiteinfoModelResponse>(
            WikimediaEndpoints.Api,
            [.. QueryParams(WikimediaEndpoints.ActionQuery), .. Meta(WikimediaEndpoints.MetaSiteinfo)]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Query.General.Generator.Should().StartWith(GeneratorPrefix);
    }
}
