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
public class ParamValidationTests : WikipediaRequestHelper
{
    [Test]
    [Category("Negative")]
    [Description("22.1 Non-integer rclimit returns badinteger (probe 2026-12-31)")]
    public async Task RecentChanges_BadRclimit_ReturnsBadInteger()
    {
        var response = await Get<ApiErrorModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. QueryWithParam(JsonFields.List, WikimediaEndpoints.ListRecentChanges),
                Param(JsonFields.RcLimit, BadIntegerValue)
            ]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Error.Code.Should().Be(ErrorBadInteger);
        response.Data.Error.Info.Should().Contain(JsonFields.RcLimit);
    }

    [Test]
    [Category("Negative")]
    [Description("22.2 Non-integer lelimit returns badinteger (probe 2026-12-31)")]
    public async Task LogEvents_BadLelimit_ReturnsBadInteger()
    {
        var response = await Get<ApiErrorModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. QueryWithParam(JsonFields.List, WikimediaEndpoints.ListLogEvents),
                Param(JsonFields.LeLimit, BadIntegerValue)
            ]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Error.Code.Should().Be(ErrorBadInteger);
        response.Data.Error.Info.Should().Contain(JsonFields.LeLimit);
    }

    [Test]
    [Category("Negative")]
    [Description("22.3 Non-integer ailimit returns badinteger (probe 2026-12-31)")]
    public async Task AllImages_BadAilimit_ReturnsBadInteger()
    {
        var response = await Get<ApiErrorModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. QueryWithParam(JsonFields.List, WikimediaEndpoints.ListAllImages),
                Param(JsonFields.AiLimit, BadIntegerValue)
            ]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Error.Code.Should().Be(ErrorBadInteger);
        response.Data.Error.Info.Should().Contain(JsonFields.AiLimit);
    }

    [Test]
    [Category("Negative")]
    [Description("22.4 Non-integer pslimit returns badinteger (probe 2026-12-31)")]
    public async Task PrefixSearch_BadPslimit_ReturnsBadInteger()
    {
        var response = await Get<ApiErrorModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. QueryWithParam(JsonFields.List, WikimediaEndpoints.ListPrefixSearch),
                Param(JsonFields.PsSearch, PrefixSearchPrefix),
                Param(JsonFields.PsLimit, BadIntegerValue)
            ]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Error.Code.Should().Be(ErrorBadInteger);
        response.Data.Error.Info.Should().Contain(JsonFields.PsLimit);
    }

    [Test]
    [Category("Negative")]
    [Description("22.5 Non-integer uclimit returns badinteger (probe 2026-12-31)")]
    public async Task UserContribs_BadUclimit_ReturnsBadInteger()
    {
        var response = await Get<ApiErrorModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. QueryWithParam(JsonFields.List, WikimediaEndpoints.ListUserContribs),
                Param(JsonFields.UcUser, ExistingUser),
                Param(JsonFields.UcLimit, BadIntegerValue)
            ]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Error.Code.Should().Be(ErrorBadInteger);
        response.Data.Error.Info.Should().Contain(JsonFields.UcLimit);
    }

    [Test]
    [Category("Regression")]
    [Description("22.6 Unrecognized srnamespace warns but still returns results (OB §22)")]
    public async Task Search_BadSrnamespaceWarnsAndReturns()
    {
        var response = await Get<SearchModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. QueryParams(WikimediaEndpoints.ActionQuery),
                .. SearchList(),
                .. Search(WikipediaSearchTerm),
                Param(JsonFields.SrNamespace, BadIntegerValue)
            ]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Content.Should().Contain("warnings", "an unrecognized srnamespace must warn, not error");
        response.Data!.Query.Search.Should().NotBeEmpty();
    }

    [Test]
    [Category("Regression")]
    [Description("22.7 Unrecognized list value warns with batchcomplete (OB §22)")]
    public async Task Query_BadListWarnsOnly()
    {
        var response = await Get<SearchModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. QueryParams(WikimediaEndpoints.ActionQuery),
                Param(JsonFields.List, "boguslist")
            ]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Content.Should().Contain("warnings", "an unrecognized list value must warn, not error");
        response.Content.Should().Contain("batchcomplete");
    }

    [Test]
    [Category("Regression")]
    [Description("22.8 Unrecognized meta value warns with batchcomplete (OB §22)")]
    public async Task Query_BadMetaWarnsOnly()
    {
        var response = await Get<SiteinfoModelResponse>(
            WikimediaEndpoints.Api,
            [
                .. QueryParams(WikimediaEndpoints.ActionQuery),
                Param(JsonFields.Meta, "bogusmeta")
            ]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Content.Should().Contain("warnings", "an unrecognized meta value must warn, not error");
        response.Content.Should().Contain("batchcomplete");
    }
}