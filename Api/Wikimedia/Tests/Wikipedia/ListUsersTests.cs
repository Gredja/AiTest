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
public class ListUsersTests : WikipediaRequestHelper
{
    [Test]
    [Category("HealthCheck")]
    [Description("16.1 Status code is 200 for list=users (OB §16)")]
    public async Task ListUsers_ReturnsOk()
    {
        var response = await Get<UsersModelResponse>(
            WikimediaEndpoints.Api,
            UsersParams(ExistingUser));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
    }

    [Test]
    [Category("Smoke")]
    [Description("16.2 Existing user has positive userid (OB §16)")]
    public async Task ListUsers_ExistingUserHasPositiveId()
    {
        var response = await Get<UsersModelResponse>(
            WikimediaEndpoints.Api,
            UsersParams(ExistingUser));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        var user = response.Data!.Query.Users.Single();
        user.Name.Should().Be(ExistingUser);
        user.Userid.Should().BePositive();
        user.Missing.Should().BeNull();
    }

    [Test]
    [Category("Regression")]
    [Description("16.3 Pipe-separated mix returns found + missing entries (OB §16)")]
    public async Task ListUsers_PipeMixReturnsFoundAndMissing()
    {
        var response = await Get<UsersModelResponse>(
            WikimediaEndpoints.Api,
            UsersParams($"{ExistingUser}|{MissingUser}"));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Query.Users.Should().HaveCount(2);
        response.Data.Query.Users.Single(user => user.Name == ExistingUser).Userid.Should().BePositive();
        response.Data.Query.Users.Single(user => user.Name == MissingUser).Missing.Should().NotBeNull();
    }

    [Test]
    [Category("Regression")]
    [Description("16.4 Empty ususers returns empty array, not an error (OB §16)")]
    public async Task ListUsers_EmptyParamReturnsEmptyList()
    {
        var response = await Get<UsersModelResponse>(
            WikimediaEndpoints.Api,
            UsersParams(string.Empty));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Query.Users.Should().BeEmpty();
    }

    [Test]
    [Category("Negative")]
    [Description("16.5 Nonexistent single user carries the missing marker (OB §16)")]
    public async Task ListUsers_MissingUserHasMarker()
    {
        var response = await Get<UsersModelResponse>(
            WikimediaEndpoints.Api,
            UsersParams(MissingUser));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        var user = response.Data!.Query.Users.Single();
        user.Name.Should().Be(MissingUser);
        user.Missing.Should().NotBeNull();
        user.Userid.Should().BeNull();
    }
}