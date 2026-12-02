using Core.Models.GitHub;
using Core.Generators;
using Core.Config;
using Core.Helpers;
using Core.Helpers.GitHub;
using System.Net;
using FluentAssertions;
using RestSharp;
using static Core.Helpers.GitHub.GitHubParamHelper;
using static Core.Helpers.TestDataConstants;

namespace Api.GitHub.PullRequests;

[TestFixture]
[AllureNUnit]
[Category("GitHub")]
public class MergePullRequestTests : GitHubTestBase
{
    private readonly List<(int Number, string HeadBranch, string BaseBranch)> _createdPullRequests = [];

    [Test]
    [Category("HealthCheck")]
    [Description("23.1 PUT merge returns 200 with merged=true")]
    public async Task MergePullRequest_ReturnsMerged()
    {
        var (pullNumber, headBranch, baseBranch) = await CreateScratchPullRequestAsync(
            $"Scratch {DataGenerator.RandomString(TitleRandomLength)}");

        _createdPullRequests.Add((pullNumber, headBranch, baseBranch));

        var merged = await WaitHelper.WaitUntilAsync(
            () => Put<Dictionary<string, object>, PullRequestMergeModelResponse>(
                GitHubEndpoints.RepoPullRequestMerge,
                new Dictionary<string, object>(),
                PullParams(pullNumber)),
            response => response.StatusCode == HttpStatusCode.OK);

        merged.IsSuccess.Should().BeTrue(
            $"merge must return 200 once the PR is mergeable; elapsed {merged.Elapsed}, attempts {merged.Attempts}, last status {merged.LastValue?.StatusCode}");
        merged.LastValue!.Data.Should().NotBeNull(MergeResponseHasBodyMessage);
        merged.LastValue!.Data!.IsMerged.Should().BeTrue(MergeReportsMergedTrueMessage);
    }

    [Test]
    [Category("Regression")]
    [Description("23.2 Re-merge returns 200 (idempotent once the merge state settles)")]
    public async Task MergePullRequest_Twice_Returns200Again()
    {
        var (pullNumber, headBranch, baseBranch) = await CreateScratchPullRequestAsync(
            $"Scratch {DataGenerator.RandomString(TitleRandomLength)}");

        _createdPullRequests.Add((pullNumber, headBranch, baseBranch));

        var first = await WaitHelper.WaitUntilAsync(
            () => Put<Dictionary<string, object>, object>(
                GitHubEndpoints.RepoPullRequestMerge,
                new Dictionary<string, object>(),
                PullParams(pullNumber)),
            response => response.StatusCode == HttpStatusCode.OK);
        first.IsSuccess.Should().BeTrue(
            $"first merge must return 200 once the PR is mergeable; elapsed {first.Elapsed}, attempts {first.Attempts}, last status {first.LastValue?.StatusCode}");

        // An immediate second PUT may race the settling merge state (405 observed 2026-10-09) —
        // idempotency is only guaranteed once the merge has settled, so poll
        var second = await WaitHelper.WaitUntilAsync(
            () => Put<Dictionary<string, object>, object>(
                GitHubEndpoints.RepoPullRequestMerge,
                new Dictionary<string, object>(),
                PullParams(pullNumber)),
            response => response.StatusCode == HttpStatusCode.OK);
        second.IsSuccess.Should().BeTrue(
            $"re-merge must be idempotent 200 once the merge settles; elapsed {second.Elapsed}, attempts {second.Attempts}, last status {second.LastValue?.StatusCode}");
    }

    [Test]
    [Category("Smoke")]
    [Description("23.3 Content-Type is application/json")]
    public async Task MergePullRequest_ContentTypeIsJson()
    {
        var (pullNumber, headBranch, baseBranch) = await CreateScratchPullRequestAsync(
            $"Scratch {DataGenerator.RandomString(TitleRandomLength)}");

        _createdPullRequests.Add((pullNumber, headBranch, baseBranch));

        // Same settle-race as 23.1: an immediate PUT can return a transient 405 before the
        // fresh PR becomes mergeable — poll until 200, then assert the content type
        var merged = await WaitHelper.WaitUntilAsync(
            () => Put<Dictionary<string, object>, object>(
                GitHubEndpoints.RepoPullRequestMerge,
                new Dictionary<string, object>(),
                PullParams(pullNumber)),
            response => response.StatusCode == HttpStatusCode.OK);

        merged.IsSuccess.Should().BeTrue(
            $"merge must return 200 once mergeable; elapsed {merged.Elapsed}, attempts {merged.Attempts}, last status {merged.LastValue?.StatusCode}");
        merged.LastValue!.ContentType.Should().Contain(AssertHelper.JsonContentType);
    }

    [Test]
    [Category("Negative")]
    [Description("23.4 Merge without auth returns 401")]
    public async Task MergePullRequest_NoAuth_ReturnsUnauthorized()
    {
        var request = new RestRequest(GitHubEndpoints.RepoPullRequestMerge, Method.Put)
        {
            RequestFormat = DataFormat.Json
        };
        request.AddJsonBody(new Dictionary<string, object>());
        AddParams(request, PullParams(ExistingPullNumber));

        var response = await Client.ExecuteAsync(request);

        response.ShouldHaveError(HttpStatusCode.Unauthorized, GitHubErrors.RequiresAuthentication);
    }

    [Test]
    [Category("Negative")]
    [Description("23.5 Invalid token returns 401")]
    public async Task MergePullRequest_InvalidToken_ReturnsUnauthorized()
    {
        var request = new RestRequest(GitHubEndpoints.RepoPullRequestMerge, Method.Put)
        {
            RequestFormat = DataFormat.Json
        };
        request.AddHeader(AuthorizationHeader, InvalidAuthorization);
        request.AddJsonBody(new Dictionary<string, object>());
        AddParams(request, PullParams(ExistingPullNumber));

        var response = await Client.ExecuteAsync(request);

        response.ShouldHaveError(HttpStatusCode.Unauthorized, GitHubErrors.BadCredentials);
    }

    [Test]
    [Category("Negative")]
    [Description("23.6 Non-existent PR returns 404")]
    public async Task MergePullRequest_NonExistentPull_ReturnsNotFound()
    {
        var pulls = await Get<List<PullRequestModelResponse>>(GitHubEndpoints.RepoPullRequests,
            [.. TestRepoParam(), .. StateParam(GitHubEndpoints.StateAll)]);
        pulls.ShouldHaveStatusCode(HttpStatusCode.OK);
        pulls.Data.Should().NotBeEmpty(EntryCriteriaRepoDataMessage);
        var nonExistentPullNumber = pulls.Data!.Max(pull => pull.Number) + GitHubEndpoints.NonExistentIdOffset;

        var response = await Put<Dictionary<string, object>, object>(
            GitHubEndpoints.RepoPullRequestMerge,
            new Dictionary<string, object>(),
            PullParams(nonExistentPullNumber));

        response.ShouldHaveError(HttpStatusCode.NotFound, GitHubErrors.NotFound);
    }

    [Test]
    [Category("Negative")]
    [Description("23.7 Non-existent repo returns 404")]
    public async Task MergePullRequest_NonExistentRepo_ReturnsNotFound()
    {
        var response = await Put<Dictionary<string, object>, object>(
            GitHubEndpoints.RepoPullRequestMerge,
            new Dictionary<string, object>(),
            [.. RepoParam(GitHubEndpoints.NonExistentUser, GitHubEndpoints.NonExistentRepoName),
             .. PullRequestNumberParam(1)]);

        response.ShouldHaveError(HttpStatusCode.NotFound, GitHubErrors.NotFound);
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        foreach (var (number, headBranch, baseBranch) in _createdPullRequests)
        {
            await CleanupPullRequestAsync(number, headBranch, baseBranch);
        }
    }
}
