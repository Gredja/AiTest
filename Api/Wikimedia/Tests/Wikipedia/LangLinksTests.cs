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
public class LangLinksTests : WikipediaRequestHelper
{
    [Test]
    [Category("HealthCheck")]
    [Description("20.1 Status code is 200 for prop=langlinks (OB §20)")]
    public async Task LangLinks_ReturnsOk()
    {
        var response = await Get<LangLinksModelResponse>(
            WikimediaEndpoints.Api,
            LangLinksParams(WikimediaEndpoints.MainpageTitle));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
    }

    [Test]
    [Category("Smoke")]
    [Description("20.2 Main Page has language links (OB §20)")]
    public async Task LangLinks_MainPageHasLanguageLinks()
    {
        var response = await Get<LangLinksModelResponse>(
            WikimediaEndpoints.Api,
            LangLinksParams(WikimediaEndpoints.MainpageTitle));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        var page = response.Data!.Query.Pages.Values.Single();
        page.Langlinks.Should().NotBeEmpty();
    }

    [Test]
    [Category("Regression")]
    [Description("20.3 Each langlink has 2-letter lang code and non-empty title (OB §20)")]
    public async Task LangLinks_EachLinkHasLangAndTitle()
    {
        var response = await Get<LangLinksModelResponse>(
            WikimediaEndpoints.Api,
            LangLinksParams(WikimediaEndpoints.MainpageTitle));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        var page = response.Data!.Query.Pages.Values.Single();
        page.Langlinks.Should().OnlyContain(link =>
            link.Lang.Length >= 2 && !string.IsNullOrWhiteSpace(link.Content));
    }
    [Test]
    [Category("Regression")]
    [Description("20.4 Page without langlinks omits the key — absent, not empty (probe Boron 2026-12-31)")]
    public async Task LangLinks_PageWithoutLanglinksOmitsKey()
    {
        var response = await Get<LangLinksModelResponse>(
            WikimediaEndpoints.Api,
            LangLinksParams("Boron"));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        var page = response.Data!.Query.Pages.Values.Single();
        page.Langlinks.Should().BeNull();
    }
}