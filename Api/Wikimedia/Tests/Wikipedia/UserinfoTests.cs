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
public class UserinfoTests : WikipediaRequestHelper
{
    [Test]
    [Category("Smoke")]
    [Description("4.1 Anonymous userinfo has id 0 and IP as name (OB §4)")]
    public async Task Userinfo_AnonymousHasZeroId()
    {
        var response = await Get<UserinfoModelResponse>(
            WikimediaEndpoints.Api,
            [.. QueryParams(WikimediaEndpoints.ActionQuery), .. Meta(WikimediaEndpoints.MetaUserinfo)]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Query.Userinfo.Id.Should().Be(0);
        response.Data.Query.Userinfo.Name.Should().NotBeNullOrWhiteSpace();
    }

    [Test]
    [Category("Regression")]
    [Description("4.2 Anonymous rights include read (OB §4)")]
    public async Task Userinfo_AnonymousHasReadRight()
    {
        var response = await Get<UserinfoModelResponse>(
            WikimediaEndpoints.Api,
            [.. QueryParams(WikimediaEndpoints.ActionQuery), .. Meta(WikimediaEndpoints.MetaUserinfo), Param(JsonFields.Uiprop, WikimediaEndpoints.UipropRights)]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Query.Userinfo.Rights.Should().Contain("read");
    }
}
