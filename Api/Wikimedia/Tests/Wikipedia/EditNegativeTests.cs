using System.Net;
using Core.Config;
using Core.Helpers;
using Core.Models.Wikimedia;
using FluentAssertions;
using static Api.Wikimedia.Helpers.WikimediaTestData;
using static Api.Wikimedia.Helpers.WikimediaParamHelper;
using static Core.Helpers.ParamHelper;

namespace Api.Wikimedia.Wikipedia;

[TestFixture]
[AllureNUnit]
[NonParallelizable]
[Category("Wikipedia")]
public class EditNegativeTests : WikipediaRequestHelper
{
    [Test]
    [Category("Negative")]
    [Description("6.1 Edit without token returns missingparam (OB §6)")]
    public async Task Edit_WithoutToken_ReturnsMissingParam()
    {
        var response = await PostForm<ApiErrorModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. QueryParams(WikimediaEndpoints.ActionEdit),
                Query(JsonFields.Title, WikimediaEndpoints.ExistingWikiPageTitle),
                Query(JsonFields.Text, ProbeEditText)
            ]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Error.Code.Should().Be(ErrorMissingParam);
        response.Data.Error.Info.Should().Be(MissingTokenInfo);
    }

    [Test]
    [Category("Negative")]
    [Description("6.2 Edit without title returns missingparam with title info (OB §6)")]
    public async Task Edit_WithoutTitle_ReturnsMissingTitleInfo()
    {
        var response = await PostForm<ApiErrorModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. QueryParams(WikimediaEndpoints.ActionEdit),
                Query(JsonFields.Text, ProbeEditText),
                Query(JsonFields.Token, AnonCsrfToken)
            ]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Error.Code.Should().Be(ErrorMissingParam);
        response.Data.Error.Info.Should().Be(MissingTitleInfo);
    }

    [Test]
    [Category("Negative")]
    [Description("6.3 Token passed in query string returns mustpostparams (OB §6)")]
    public async Task Edit_TokenInQueryString_ReturnsMustPostParams()
    {
        var response = await Get<ApiErrorModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. QueryParams(WikimediaEndpoints.ActionEdit),
                Query(JsonFields.Title, WikimediaEndpoints.ExistingWikiPageTitle),
                Query(JsonFields.Text, ProbeEditText),
                Query(JsonFields.Token, AnonCsrfToken)
            ]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Error.Code.Should().Be(ErrorMustPostParams);
    }

    [Test]
    [Category("Negative")]
    [Description("6.4 Edit with garbage token returns badtoken (OB §6)")]
    public async Task Edit_BadToken_ReturnsBadToken()
    {
        var response = await PostForm<ApiErrorModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. QueryParams(WikimediaEndpoints.ActionEdit),
                Query(JsonFields.Title, WikimediaEndpoints.ExistingWikiPageTitle),
                Query(JsonFields.Text, ProbeEditText),
                Query(JsonFields.Token, BadToken)
            ]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Error.Code.Should().Be(ErrorBadToken);
        response.Data.Error.Info.Should().Be(BadTokenInfo);
    }

    [Test]
    [Category("Negative")]
    [Description("6.5 Anonymous edit is rejected — captcha wall or anon-edit throttle (OB §6)")]
    public async Task Edit_Anonymous_IsRejected()
    {
        var tokenResponse = await Get<TokensModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. QueryParams(WikimediaEndpoints.ActionQuery),
                .. Meta(WikimediaEndpoints.MetaTokens),
                .. TokenType(WikimediaEndpoints.TokenTypeCsrf)
            ]);
        tokenResponse.ShouldHaveStatusCode(HttpStatusCode.OK);

        var response = await PostForm<ApiErrorModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. QueryParams(WikimediaEndpoints.ActionEdit),
                Query(JsonFields.Title, WikimediaEndpoints.ExistingWikiPageTitle),
                Query(JsonFields.Text, ProbeEditText),
                Query(JsonFields.Token, tokenResponse.Data!.Query.Tokens.Csrftoken)
            ]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        var rejectedByCaptcha = response.Content?.Contains(CaptchaMarker) ?? false;
        var rejectedByThrottle = response.Content?.Contains(ThrottleErrorMarker) ?? false;
        (rejectedByCaptcha || rejectedByThrottle)
            .Should().BeTrue($"expected captcha or throttle rejection, raw: {response.Content}");
    }
}
