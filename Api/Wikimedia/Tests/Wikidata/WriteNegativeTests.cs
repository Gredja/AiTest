using System.Net;
using Core.Config;
using Core.Helpers;
using Core.Models.Wikimedia;
using FluentAssertions;
using static Api.Wikimedia.Helpers.WikimediaTestData;
using static Api.Wikimedia.Helpers.WikimediaParamHelper;
using static Core.Helpers.ParamHelper;

namespace Api.Wikimedia.Wikidata;

[TestFixture]
[AllureNUnit]
[NonParallelizable]
[Category("Wikidata")]
public class WriteNegativeTests : WikidataRequestHelper
{
    [Test]
    [Category("Negative")]
    [Description("11.1 wbcreateclaim without token returns missingparam (OB §11)")]
    public async Task CreateClaim_WithoutToken_ReturnsMissingParam()
    {
        var response = await PostForm<ApiErrorModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. QueryParams(WikimediaEndpoints.ActionCreateClaim),
                Query(JsonFields.Entity, WikimediaEndpoints.ExistingWikidataEntityId),
                Query(JsonFields.Property, WikidataPropertyId),
                Query(JsonFields.SnakType, SnakValueType),
                Query(JsonFields.Value, ValidItemSnakValue)
            ]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Error.Code.Should().Be(ErrorMissingParam);
        response.Data.Error.Info.Should().Be(MissingTokenInfo);
    }

    [Test]
    [Category("Negative")]
    [Description("11.2 wbcreateclaim with garbage token returns badtoken (OB §11)")]
    public async Task CreateClaim_BadToken_ReturnsBadToken()
    {
        var response = await PostForm<ApiErrorModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. QueryParams(WikimediaEndpoints.ActionCreateClaim),
                Query(JsonFields.Entity, WikimediaEndpoints.ExistingWikidataEntityId),
                Query(JsonFields.Property, WikidataPropertyId),
                Query(JsonFields.SnakType, SnakValueType),
                Query(JsonFields.Value, ValidItemSnakValue),
                Query(JsonFields.Token, BadToken)
            ]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Error.Code.Should().Be(ErrorBadToken);
        response.Data.Error.Info.Should().Be(BadTokenInfo);
    }

    [Test]
    [Category("Negative")]
    [Description("11.3 wbcreateclaim with malformed snak returns invalid-snak (OB §11)")]
    public async Task CreateClaim_InvalidSnak_ReturnsInvalidSnak()
    {
        var response = await PostForm<ApiErrorModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. QueryParams(WikimediaEndpoints.ActionCreateClaim),
                Query(JsonFields.Entity, WikimediaEndpoints.ExistingWikidataEntityId),
                Query(JsonFields.Property, WikidataPropertyId),
                Query(JsonFields.SnakType, SnakValueType),
                Query(JsonFields.Value, InvalidSnakValue),
                Query(JsonFields.Token, AnonCsrfToken)
            ]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Error.Code.Should().Be(ErrorInvalidSnak);
    }

    [Test]
    [Category("Negative")]
    [Description("11.4 Anonymous wbsetlabel is rejected (OB §11, unstable code — only rejection asserted)")]
    public async Task SetLabel_Anonymous_IsRejected()
    {
        var response = await PostForm<ApiErrorModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. QueryParams(WikimediaEndpoints.ActionSetLabel),
                Query(JsonFields.Id, WikimediaEndpoints.ExistingWikidataEntityId),
                Query(JsonFields.Language, WikidataLabelLanguage),
                Query(JsonFields.Value, WikimediaEndpoints.ExistingWikidataEntityEnglishLabel),
                Query(JsonFields.Token, AnonCsrfToken)
            ]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Error.Should().NotBeNull();
        response.Data.Error.Code.Should().NotBeNullOrWhiteSpace();
    }

    [Test]
    [Category("Negative")]
    [Description("11.5 wbsetlabel without language returns missingparam (OB §26)")]
    public async Task SetLabel_MissingLanguage_ReturnsMissingParam()
    {
        var response = await PostForm<ApiErrorModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. QueryParams(WikimediaEndpoints.ActionSetLabel),
                Query(JsonFields.Id, WikimediaEndpoints.ExistingWikidataEntityId),
                Query(JsonFields.Value, "probe"),
                Query(JsonFields.Token, AnonCsrfToken)
            ]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Error.Code.Should().Be(ErrorMissingParam);
        response.Data.Error.Info.Should().Contain(JsonFields.Language);
    }
}