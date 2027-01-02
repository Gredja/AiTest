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
public class GeneratorSearchTests : WikipediaRequestHelper
{
    [Test]
    [Category("HealthCheck")]
    [Description("21.1 Status code is 200 for generator=search (OB §21)")]
    public async Task GeneratorSearch_ReturnsOk()
    {
        var response = await Get<PageInfoModelResponse>(
            WikimediaEndpoints.Api,
            GeneratorParams(WikimediaEndpoints.SearchSandboxTerm));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
    }

    [Test]
    [Category("Smoke")]
    [TestCase("Sandbox")]
    [TestCase("Wikipedia")]
    [Description("21.2 Generator returns keyed pages for known terms (OB §21)")]
    public async Task GeneratorSearch_ReturnsKeyedPages(string term)
    {
        var response = await Get<PageInfoModelResponse>(
            WikimediaEndpoints.Api,
            GeneratorParams(term));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Query.Pages.Should().NotBeEmpty();
    }

    [Test]
    [Category("Regression")]
    [Description("21.3 Generated pages carry positive pageid and rank index (OB §21)")]
    public async Task GeneratorSearch_PagesHaveIdsAndIndex()
    {
        var response = await Get<PageInfoModelResponse>(
            WikimediaEndpoints.Api,
            GeneratorParams(WikimediaEndpoints.SearchSandboxTerm));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Query.Pages.Values.Should().OnlyContain(page =>
            page.PageId > 0 && page.Index > 0);
    }
}