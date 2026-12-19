using Core.Models.GitHub;
using Core.Generators;
using Core.Generators.GitHub;
using Core.Config;
using Core.Helpers;
using System.Net;
using FluentAssertions;
using static Core.Helpers.GitHub.GitHubParamHelper;
using static Core.Helpers.TestDataConstants;
using E2E.GitHub.Tests.Support;

namespace E2E.GitHub.Tests;

[TestFixture]
[AllureNUnit]
[Category("GitHubE2E")]
public class PullRequestFlowTests : GitHubE2ETestBase
{
    private readonly List<(int Number, string HeadBranch, string BaseBranch)> _createdPullRequests = [];

    [Test]
    [Category("Regression")]
    [Description("E2E-2 Pull request flow: create branch → create PR → verify → merge → verify merged")]
    public async Task PullRequestFlow_Create_Verify_Merge()
    {
        var title = $"E2E {DataGenerator.RandomString(TitleRandomLength)}";
        var (pullNumber, headBranch, baseBranch) = await CreateScratchPullRequestAsync(title);
        _createdPullRequests.Add((pullNumber, headBranch, baseBranch));

        var created = await Get<PullRequestModelResponse>(GitHubEndpoints.RepoPullRequestById,
            PullParams(pullNumber));
        created.ShouldHaveStatusCode(HttpStatusCode.OK);
        created.Data!.State.Should().Be(GitHubEndpoints.StateOpen, "freshly created PR must be open");

        // request Head/Base map to nested response objects — asserted explicitly after merge below
        created.Data.ShouldMatchRequest(PullRequestGenerator.CreateWithTitle(title));

        // a fresh PR can answer a transient 405 before it becomes mergeable — poll like
        // MergePullRequestTests does instead of asserting the first attempt
        var mergeResult = await WaitHelper.WaitUntilAsync(
            () => Put<Dictionary<string, object>, PullRequestMergeModelResponse>(
                GitHubEndpoints.RepoPullRequestMerge,
                new Dictionary<string, object>(),
                PullParams(pullNumber)),
            response => response.StatusCode == HttpStatusCode.OK);

        mergeResult.IsSuccess.Should().BeTrue(
            $"merge must return 200 once the PR is mergeable; elapsed {mergeResult.Elapsed}, attempts {mergeResult.Attempts}, last status {mergeResult.LastValue?.StatusCode}");
        mergeResult.LastValue!.Data.Should().NotBeNull(MergeResponseHasBodyMessage);
        mergeResult.LastValue!.Data!.IsMerged.Should().BeTrue(MergeReportsMergedTrueMessage);

        // the list read can lag the merge — refresh until this PR shows closed and merged
        var pullsResult = await WaitHelper.WaitUntilAsync(
            () => Get<List<PullRequestModelResponse>>(GitHubEndpoints.RepoPullRequests,
                [.. TestRepoParam(), .. StateParam(GitHubEndpoints.StateAll)]),
            response => response.StatusCode == HttpStatusCode.OK
                && response.Data is not null
                && response.Data.Any(pull => pull.Number == pullNumber
                    && pull.State == GitHubEndpoints.StateClosed
                    && pull.MergedAt is not null));

        pullsResult.IsSuccess.Should().BeTrue(
            $"created PR must be listed as closed and merged after the merge; elapsed {pullsResult.Elapsed}, attempts {pullsResult.Attempts}, last status {pullsResult.LastValue?.StatusCode}");

        var mergedPull = pullsResult.LastValue!.Data!.Single(pull => pull.Number == pullNumber);
        mergedPull.State.Should().Be(GitHubEndpoints.StateClosed, "merged PR must be closed");
        mergedPull.MergedAt.Should().NotBeNull("merged PR must carry merged_at");
        mergedPull.Head.Ref.Should().Be(headBranch, "merged PR must keep the created head branch");
        mergedPull.Base.Ref.Should().Be(baseBranch, "merged PR must keep the scratch base branch");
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
