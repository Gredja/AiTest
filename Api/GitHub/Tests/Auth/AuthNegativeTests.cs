using Core.Config;
using Core.Helpers;
using Core.Helpers.GitHub;
using System.Net;

namespace Api.GitHub.Auth;

[TestFixture]
[AllureNUnit]
[Category("GitHub")]
public class AuthNegativeTests : GitHubTestBase
{
    private const string MalformedAuthorization = "Basic !!!not-a-token!!!";

    [Test]
    [Category("Negative")]
    [Description("5.8 GET /user/repos with invalid token returns 401")]
    public async Task GetUserRepos_InvalidToken_ReturnsUnauthorized()
    {
        var response = await ExecuteWithAuthorization(
            GitHubEndpoints.AuthenticatedUserRepos, InvalidAuthorization);

        response.ShouldHaveError(HttpStatusCode.Unauthorized, GitHubErrors.BadCredentials);
    }

    [Test]
    [Category("Negative")]
    [Description("5.9 GET /user/repos without Authorization header returns 401")]
    public async Task GetUserRepos_MissingAuthorization_ReturnsUnauthorized()
    {
        var response = await ExecuteWithAuthorization(
            GitHubEndpoints.AuthenticatedUserRepos, authorization: null);

        response.ShouldHaveError(HttpStatusCode.Unauthorized, GitHubErrors.RequiresAuthentication);
    }

    [Test]
    [Category("Negative")]
    [Description("5.10 GET /user/repos with malformed Authorization header returns 401")]
    public async Task GetUserRepos_MalformedAuthorization_ReturnsUnauthorized()
    {
        var response = await ExecuteWithAuthorization(
            GitHubEndpoints.AuthenticatedUserRepos, MalformedAuthorization);

        response.ShouldHaveError(HttpStatusCode.Unauthorized, GitHubErrors.BadCredentials);
    }

    [Test]
    [Category("Negative")]
    [Description("1.13 GET /repos/{owner}/{repo} with invalid token returns 401")]
    public async Task GetRepository_InvalidToken_ReturnsUnauthorized()
    {
        var response = await ExecuteWithAuthorization(
            GitHubEndpoints.ReposById, InvalidAuthorization, TestRepoParam());

        response.ShouldHaveError(HttpStatusCode.Unauthorized, GitHubErrors.BadCredentials);
    }

    [Test]
    [Category("Negative")]
    [Description("16.11 GET /rate_limit with invalid token returns 401")]
    public async Task GetRateLimit_InvalidToken_ReturnsUnauthorized()
    {
        var response = await ExecuteWithAuthorization(
            GitHubEndpoints.RateLimit, InvalidAuthorization);

        response.ShouldHaveError(HttpStatusCode.Unauthorized, GitHubErrors.BadCredentials);
    }
}
