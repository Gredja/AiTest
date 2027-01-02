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
public class CategoryMembersTests : WikipediaRequestHelper
{
    [Test]
    [Category("HealthCheck")]
    [Description("19.1 Status code is 200 for list=categorymembers (OB §19)")]
    public async Task CategoryMembers_ReturnsOk()
    {
        var response = await Get<CategoryMembersModelResponse>(
            WikimediaEndpoints.Api,
            CategoryMembersParams(WikimediaEndpoints.CategoryWithMembers));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
    }

    [Test]
    [Category("Smoke")]
    [Description("19.2 Category members list is non-empty (OB §19)")]
    public async Task CategoryMembers_ReturnsNonEmptyList()
    {
        var response = await Get<CategoryMembersModelResponse>(
            WikimediaEndpoints.Api,
            CategoryMembersParams(WikimediaEndpoints.CategoryWithMembers));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Query.CategoryMembers.Should().NotBeEmpty();
    }

    [Test]
    [Category("Smoke")]
    [Description("19.4 Category:Test has members (probe 2026-12-31)")]
    public async Task CategoryMembers_TestCategoryHasMembers()
    {
        var response = await Get<CategoryMembersModelResponse>(
            WikimediaEndpoints.Api,
            CategoryMembersParams("Category:Test"));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Query.CategoryMembers.Should().NotBeEmpty();
    }

    [Test]
    [Category("Regression")]
    [Description("19.3 Each member has positive pageid and non-empty title (OB §19)")]
    public async Task CategoryMembers_EachMemberHasValidFields()
    {
        var response = await Get<CategoryMembersModelResponse>(
            WikimediaEndpoints.Api,
            CategoryMembersParams(WikimediaEndpoints.CategoryWithMembers));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Query.CategoryMembers.Should().OnlyContain(member =>
            member.PageId > 0 && !string.IsNullOrWhiteSpace(member.Title));
    }
}