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
public class GetAllPagesTests : WikipediaRequestHelper
{
    [Test]
    [Category("HealthCheck")]
    [Description("13.1 Status code is 200 for list=allpages (OB §13)")]
    public async Task GetAllPages_ReturnsOk()
    {
        var response = await Get<AllPagesModelResponse>(WikimediaEndpoints.Api, AllPagesParams());

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
    }

    [Test]
    [Category("Smoke")]
    [Description("13.2 Allpages returns non-empty list (OB §13)")]
    public async Task GetAllPages_ReturnsNonEmptyList()
    {
        var response = await Get<AllPagesModelResponse>(WikimediaEndpoints.Api, AllPagesParams());

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Query.AllPages.Should().NotBeEmpty();
    }

    [Test]
    [Category("Regression")]
    [Description("13.3 Each page has positive pageid, ns 0 and non-empty title (OB §13)")]
    public async Task GetAllPages_EachPageHasValidFields()
    {
        var response = await Get<AllPagesModelResponse>(WikimediaEndpoints.Api, AllPagesParams());

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Query.AllPages.Should().OnlyContain(page =>
            page.PageId > 0 && page.Namespace == 0 && !string.IsNullOrWhiteSpace(page.Title));
    }

    [Test]
    [Category("Negative")]
    [Description("13.4 Non-integer aplimit returns badinteger (OB §13)")]
    public async Task GetAllPages_BadAplimit_ReturnsBadInteger()
    {
        var response = await Get<ApiErrorModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. QueryParams(WikimediaEndpoints.ActionQuery),
                Param(JsonFields.List, WikimediaEndpoints.ListAllPages),
                Param(JsonFields.ApLimit, BadIntegerValue)
            ]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Error.Code.Should().Be(ErrorBadInteger);
        response.Data.Error.Info.Should().Contain(JsonFields.ApLimit);
    }

    [Test]
    [Category("Performance")]
    [Description("13.5 Response time < 5 seconds")]
    public async Task GetAllPages_ResponseTimeIsAcceptable()
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var response = await Get<AllPagesModelResponse>(WikimediaEndpoints.Api, AllPagesParams());
        stopwatch.Stop();

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        AssertHelper.ShouldBeWithinResponseBudget(stopwatch.ElapsedMilliseconds);
    }
}