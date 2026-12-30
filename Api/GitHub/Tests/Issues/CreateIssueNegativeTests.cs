using Core.Models.GitHub;
using Core.Generators.GitHub;
using Core.Config;
using Core.Helpers;
using Core.Helpers.GitHub;
using System.Net;
using RestSharp;
using static Core.Helpers.GitHub.GitHubParamHelper;
using static Core.Helpers.TestDataConstants;

namespace Api.GitHub.Issues;

[TestFixture]
[AllureNUnit]
[Category("GitHub")]
public class CreateIssueNegativeTests : GitHubTestBase
{
    [Test]
    [Category("Negative")]
    [Description("17.2 POST without title returns 422 naming the missing field")]
    public async Task CreateIssue_MissingTitle_ReturnsUnprocessableEntity()
    {
        var body = new Dictionary<string, object> { [JsonFields.Body] = "Body without title" };

        var response = await Post<Dictionary<string, object>, IssueModelResponse>(
            GitHubEndpoints.RepoIssues, body, TestRepoParam());

        response.ShouldHaveError(HttpStatusCode.UnprocessableEntity, GitHubErrors.MissingTitle);
    }

    [Test]
    [Category("Negative")]
    [Description("17.3 POST with labels null returns 422 naming the invalid field")]
    public async Task CreateIssue_LabelsNull_ReturnsUnprocessableEntity()
    {
        var body = new Dictionary<string, object?> { [JsonFields.Title] = ProbeTitle, [JsonFields.Labels] = null };

        var response = await Post<Dictionary<string, object?>, IssueModelResponse>(
            GitHubEndpoints.RepoIssues, body, TestRepoParam());

        response.ShouldHaveError(HttpStatusCode.UnprocessableEntity, GitHubErrors.LabelsNull);
    }

    [Test]
    [Category("Negative")]
    [Description("17.4 POST without auth returns 401 with documented message")]
    public async Task CreateIssue_NoAuthorization_ReturnsUnauthorized()
    {
        var request = new RestRequest(GitHubEndpoints.RepoIssues, Method.Post)
        {
            RequestFormat = DataFormat.Json
        };
        request.AddJsonBody(new Dictionary<string, object> { [JsonFields.Title] = ProbeTitle, [JsonFields.Body] = ProbeTitle });

        var response = await Client.ExecuteAsync(request);

        response.ShouldHaveError(HttpStatusCode.Unauthorized, GitHubErrors.RequiresAuthentication);
    }

    [Test]
    [Category("Negative")]
    [Description("17.5 POST to non-existent repo returns 404 with documented message")]
    public async Task CreateIssue_NonExistentRepo_ReturnsNotFound()
    {
        var body = new Dictionary<string, object> { [JsonFields.Title] = ProbeTitle };

        var response = await Post<Dictionary<string, object>, IssueModelResponse>(
            GitHubEndpoints.RepoIssues, body,
            RepoParam(GitHubEndpoints.NonExistentUser, GitHubEndpoints.NonExistentRepoName));

        response.ShouldHaveError(HttpStatusCode.NotFound, GitHubErrors.NotFound);
    }

    [Test]
    [Category("Negative")]
    [Description("17.6 DELETE issue returns 404 (endpoint absent, documented)")]
    public async Task DeleteIssue_ReturnsNotFound()
    {
        var response = await Delete<object>(GitHubEndpoints.RepoIssueById,
            [.. TestRepoParam(), .. IssueNumberParam(ExistingIssueNumber)]);

        response.ShouldHaveError(HttpStatusCode.NotFound, GitHubErrors.NotFound);
    }

    [Test]
    [Category("Negative")]
    [Description("17.18 Invalid token returns 401 with Bad credentials")]
    public async Task CreateIssue_InvalidToken_ReturnsUnauthorized()
    {
        var request = new RestRequest(GitHubEndpoints.RepoIssues, Method.Post)
        {
            RequestFormat = DataFormat.Json
        };
        request.AddHeader(AuthorizationHeader, InvalidAuthorization);
        request.AddJsonBody(IssueGenerator.CreateRandom("Invalid token probe", "Body"));
        AddParams(request, TestRepoParam());

        var response = await Client.ExecuteAsync(request);

        response.ShouldHaveError(HttpStatusCode.Unauthorized, GitHubErrors.BadCredentials);
    }

    [Test]
    [Category("Negative")]
    [Description("17.19 POST to non-existent owner returns 404 with documented message")]
    public async Task CreateIssue_NonExistentOwner_ReturnsNotFound()
    {
        var body = new Dictionary<string, object> { [JsonFields.Title] = ProbeTitle };
        var (_, repo) = ParseRepo();

        var response = await Post<Dictionary<string, object>, IssueModelResponse>(
            GitHubEndpoints.RepoIssues, body,
            RepoParam(GitHubEndpoints.NonExistentUser, repo));

        response.ShouldHaveError(HttpStatusCode.NotFound, GitHubErrors.NotFound);
    }

    [Test]
    [Category("Negative")]
    [Description("17.20 POST with empty title returns 422 (invalid value; message probe-verified in Step 5)")]
    public async Task CreateIssue_EmptyTitle_ReturnsUnprocessableEntity()
    {
        var body = new Dictionary<string, object> { [JsonFields.Title] = string.Empty };

        var response = await Post<Dictionary<string, object>, IssueModelResponse>(
            GitHubEndpoints.RepoIssues, body, TestRepoParam());

        response.ShouldHaveError(HttpStatusCode.UnprocessableEntity, GitHubErrors.ValidationFailed);
    }
}
