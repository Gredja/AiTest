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
public class UserContribsTests : WikipediaRequestHelper
{
    [Test]
    [Category("HealthCheck")]
    [Description("21.1 Status code is 200 for list=usercontribs (OB §21)")]
    public async Task UserContribs_ReturnsOk()
    {
        var response = await Get<UserContribsModelResponse>(
            WikimediaEndpoints.Api,
            ContribsParams(ExistingUser));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
    }

    [Test]
    [Category("Regression")]
    [Description("21.2 Fresh account has no contributions — empty list, not an error (OB §21)")]
    public async Task UserContribs_FreshAccountIsEmpty()
    {
        var response = await Get<UserContribsModelResponse>(
            WikimediaEndpoints.Api,
            ContribsParams(ExistingUser));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Query.UserContribs.Should().BeEmpty();
    }
    [Test]
    [Category("Performance")]
    [Description("21.3 Response time < 5 seconds")]
    public async Task UserContribs_ResponseTimeIsAcceptable()
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var response = await Get<UserContribsModelResponse>(
            WikimediaEndpoints.Api,
            ContribsParams(ExistingUser));
        stopwatch.Stop();

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        AssertHelper.ShouldBeWithinResponseBudget(stopwatch.ElapsedMilliseconds);
    }
}