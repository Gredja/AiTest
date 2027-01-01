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
public class GetClaimsTests : WikidataRequestHelper
{
    [Test]
    [Category("HealthCheck")]
    [Description("25.1 Status code is 200 for wbgetclaims (OB §25)")]
    public async Task GetClaims_ReturnsOk()
    {
        var response = await Get<GetClaimsModelResponse>(
            WikimediaEndpoints.Api,
            ClaimsParams(WikimediaEndpoints.ExistingWikidataEntityId, WikidataPropertyId));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
    }

    [Test]
    [Category("Regression")]
    [Description("25.2 Q6 has no P31 claims — empty dictionary, not an error (OB §25)")]
    public async Task GetClaims_Q6P31IsEmptyDictionary()
    {
        var response = await Get<GetClaimsModelResponse>(
            WikimediaEndpoints.Api,
            ClaimsParams(WikimediaEndpoints.ExistingWikidataEntityId, WikidataPropertyId));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Claims.Should().NotBeNull();
        response.Data.Claims.Should().BeEmpty();
    }
}