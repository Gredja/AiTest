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
public class RecentChangesTests : WikipediaRequestHelper
{
    [Test]
    [Category("HealthCheck")]
    [Description("18.1 Status code is 200 for list=recentchanges (OB §18)")]
    public async Task RecentChanges_ReturnsOk()
    {
        var response = await Get<RecentChangesModelResponse>(WikimediaEndpoints.Api, RecentChangesParams());

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
    }

    [Test]
    [Category("Smoke")]
    [Description("18.2 Recent changes list is non-empty (OB §18)")]
    public async Task RecentChanges_ReturnsNonEmptyList()
    {
        var response = await Get<RecentChangesModelResponse>(WikimediaEndpoints.Api, RecentChangesParams());

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Query.RecentChanges.Should().NotBeEmpty();
    }

    [Test]
    [Category("Regression")]
    [Description("18.3 Each change has type, title and ISO 8601 timestamp (OB §18)")]
    public async Task RecentChanges_EachChangeHasValidFields()
    {
        var response = await Get<RecentChangesModelResponse>(WikimediaEndpoints.Api, RecentChangesParams());

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Query.RecentChanges.Should().OnlyContain(change => IsValidChange(change));
    }

    private static bool IsValidChange(RecentChange change) =>
        !string.IsNullOrWhiteSpace(change.Type)
        && !string.IsNullOrWhiteSpace(change.Title)
        && change.Revid > 0
        && DateTime.TryParse(change.Timestamp, out _);

    [Test]
    [Category("Regression")]
    [Description("18.4 rcid values are unique within the page (OB §18)")]
    public async Task RecentChanges_RcidsAreUnique()
    {
        var response = await Get<RecentChangesModelResponse>(WikimediaEndpoints.Api, RecentChangesParams());

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Query.RecentChanges.Select(change => change.Rcid).Should().OnlyHaveUniqueItems();
    }
}