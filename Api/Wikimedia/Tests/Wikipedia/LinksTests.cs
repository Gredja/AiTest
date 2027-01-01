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
public class LinksTests : WikipediaRequestHelper
{
    [Test]
    [Category("HealthCheck")]
    [Description("20.1 Status code is 200 for prop=links (OB §20)")]
    public async Task Links_ReturnsOk()
    {
        var response = await Get<LinksModelResponse>(
            WikimediaEndpoints.Api,
            LinksParams(WikimediaEndpoints.MainpageTitle));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
    }

    [Test]
    [Category("Smoke")]
    [Description("20.2 Main Page has non-empty outgoing links (OB §20)")]
    public async Task Links_MainPageHasOutgoingLinks()
    {
        var response = await Get<LinksModelResponse>(
            WikimediaEndpoints.Api,
            LinksParams(WikimediaEndpoints.MainpageTitle));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        var page = response.Data!.Query.Pages.Values.Single();
        page.Links.Should().NotBeEmpty();
    }

    [Test]
    [Category("Smoke")]
    [Description("20.4 Boron has outgoing links (probe 2026-12-31)")]
    public async Task Links_BoronHasOutgoingLinks()
    {
        var response = await Get<LinksModelResponse>(
            WikimediaEndpoints.Api,
            LinksParams("Boron"));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Query.Pages.Values.Single().Links.Should().NotBeEmpty();
    }

    [Test]
    [Category("Regression")]
    [Description("20.3 Each link has non-empty title (OB §20)")]
    public async Task Links_EachLinkHasTitle()
    {
        var response = await Get<LinksModelResponse>(
            WikimediaEndpoints.Api,
            LinksParams(WikimediaEndpoints.MainpageTitle));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        var page = response.Data!.Query.Pages.Values.Single();
        page.Links.Should().OnlyContain(link => !string.IsNullOrWhiteSpace(link.Title));
    }
}