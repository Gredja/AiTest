using Core.Config;
using Core.Generators;
using Core.Generators.GitHub;
using Core.Models.Generic;
using Core.Models.GitHub;
using RestSharp;
using System.Net;
using System.Text.RegularExpressions;
using static Core.Helpers.TestDataConstants;

namespace Core.Helpers.GitHub;

public abstract class GitHubTestBase : GitHubRequestHelper
{
    protected const int FirstPage = 1;
    protected const int DefaultPageSize = 5;
    protected const int SmallPageSize = 2;
    // Deliberately invalid credential for auth-negative tests — never a real secret
    protected const string InvalidToken = "invalid-token-sentinel";
    protected const string InvalidAuthorization = $"Bearer {InvalidToken}";

    protected static readonly string TestUsername = TestConfig.GitHubTestUsername;

    // GitHub topic naming: lowercase letters, digits and hyphens (OB §14), e.g. "api-v2"
    protected static readonly Regex TopicNamePattern = new("^[a-z0-9-]+$", RegexOptions.Compiled);

    private const string ScratchFileName = "audit-scratch.txt";
    protected const string FileMode644 = GitHubEndpoints.FileMode644;
    protected const string BlobType = GitHubEndpoints.ObjectTypeBlob;
    private const string ScratchBranchPrefix = "audit-";

    protected static List<RequestDictionaryModel> TestRepoParam()
    {
        var (owner, repo) = ParseRepo();

        return GitHubParamHelper.RepoParam(owner, repo);
    }

    protected static List<RequestDictionaryModel> PullParams(int pullNumber) =>
        [.. TestRepoParam(), .. GitHubParamHelper.PullRequestNumberParam(pullNumber)];

    protected static List<RequestDictionaryModel> MercyPreviewRepoParams() =>
        [.. TestRepoParam(), .. GitHubParamHelper.MercyPreviewParam()];

    protected static List<RequestDictionaryModel> CommentParams(long commentId) =>
        [.. TestRepoParam(), .. GitHubParamHelper.CommentIdParam(commentId)];

    protected static string RateLimitHeaderValue(RestResponse response, string headerName) =>
        response.Headers?
            .FirstOrDefault(header => header.Name.Equals(headerName, StringComparison.OrdinalIgnoreCase))
            ?.Value ?? string.Empty;

    protected static List<RequestDictionaryModel> IssueParams(int issueNumber) =>
        [.. TestRepoParam(), .. GitHubParamHelper.IssueNumberParam(issueNumber)];

    private readonly GitHubCleanupHelper _cleanup = new();

    protected Task CleanupCommentAsync(long? commentId) => _cleanup.CleanupCommentAsync(commentId);

    protected Task CleanupIssueAsync(int? issueNumber) => _cleanup.CleanupIssueAsync(issueNumber);

    protected Task CleanupInvitationAsync(long? invitationId) => _cleanup.CleanupInvitationAsync(invitationId);

    protected async Task NormalizePendingCollaboratorInvitationsAsync()
    {
        var pending = await Get<List<InvitationModelResponse>>(GitHubEndpoints.RepoInvitations, TestRepoParam());
        pending.ShouldHaveStatusCode(HttpStatusCode.OK);

        foreach (var stale in pending.Data!
                     .Where(invitation => invitation.Invitee.Login == TestConfig.GitHubCollaboratorUser))
        {
            await CleanupInvitationAsync(stale.Id);
        }
    }

    // A leftover accepted membership (invites can be accepted outside the suite) flips the
    // create-invitation status from 201 to 204 — remove it before the run (OB §28b ceiling)
    protected async Task RemoveAcceptedCollaboratorAsync()
    {
        var collaborators = await Get<List<CollaboratorModelResponse>>(
            GitHubEndpoints.RepoCollaborators, TestRepoParam());
        collaborators.ShouldHaveStatusCode(HttpStatusCode.OK);

        if (collaborators.Data!.Any(user => user.Login == TestConfig.GitHubCollaboratorUser))
        {
            var removed = await Delete<object>(GitHubEndpoints.RepoCollaboratorByUsername,
                [.. TestRepoParam(), .. GitHubParamHelper.UsernameParam(TestConfig.GitHubCollaboratorUser)]);
            removed.ShouldHaveStatusCode(HttpStatusCode.NoContent);
        }
    }

    protected Task CleanupReleaseAsync(long? releaseId) => _cleanup.CleanupReleaseAsync(releaseId);

    protected Task CleanupGitRefAsync(string refPath) => _cleanup.CleanupGitRefAsync(refPath);

    // A same-tree commit gives "No commits between" (OB §21) and an empty files list for the
    // dynamic-max PR fixtures — the scratch file guarantees both divergence and ≥1 changed file.
    protected async Task<(int Number, string HeadBranch, string BaseBranch)> CreateScratchPullRequestAsync(string title)
    {
        var headBranch = $"{ScratchBranchPrefix}{DataGenerator.RandomString(RandomNameLength)}";
        var baseBranch = $"{ScratchBranchPrefix}base-{DataGenerator.RandomString(RandomNameLength)}";

        var mainSha = await ResolveDefaultBranchShaAsync();
        var commitSha = await CreateScratchCommitAsync(headBranch, mainSha);

        // A merge must never target main (merged scratch data would change the repo — the
        // "create then remove, never keep test records" rule): every PR gets its own base
        // branch, deleted together with the head. Orphan blob/tree/commit objects are
        // unreachable and harmless; branch and PR are cleaned on any partial failure.
        PullRequestModelResponse? createdPull = null;
        var isCreated = false;
        try
        {
            await CreateScratchRefsAsync(headBranch, baseBranch, commitSha, mainSha);
            createdPull = await CreatePullRequestForScratchAsync(title, headBranch, baseBranch);
            isCreated = true;

            return (createdPull.Number, headBranch, baseBranch);
        }
        finally
        {
            if (!isCreated)
            {
                await CleanupPullRequestAsync(createdPull?.Number, headBranch, baseBranch);
            }
        }
    }

    protected async Task<string> ResolveDefaultBranchShaAsync()
    {
        var mainBranch = await Get<BranchModelResponse>(GitHubEndpoints.RepoBranchByName,
            [.. TestRepoParam(), .. GitHubParamHelper.BranchNameParam(GitHubEndpoints.DefaultBranch)]);
        mainBranch.ShouldHaveStatusCode(HttpStatusCode.OK);

        return mainBranch.Data!.Commit.Sha;
    }

    protected async Task<string> ResolveDefaultTreeShaAsync()
    {
        var commitSha = await ResolveDefaultBranchShaAsync();
        var commit = await Get<GitCommitModelResponse>(GitHubEndpoints.RepoGitCommitsById,
            [.. TestRepoParam(), .. GitHubParamHelper.GitCommitParam(commitSha)]);
        commit.ShouldHaveStatusCode(HttpStatusCode.OK);

        return commit.Data!.Tree.Sha;
    }

    private async Task<string> CreateScratchCommitAsync(string headBranch, string mainSha)
    {
        var mainCommit = await Get<GitCommitModelResponse>(GitHubEndpoints.RepoGitCommitsById,
            [.. TestRepoParam(), .. GitHubParamHelper.GitCommitParam(mainSha)]);
        mainCommit.ShouldHaveStatusCode(HttpStatusCode.OK);

        var blobSha = await CreateScratchBlobAsync(headBranch);
        var treeSha = await CreateScratchTreeAsync(mainCommit.Data!.Tree.Sha, blobSha);

        var commit = await Post<CreateGitCommitModelRequest, GitCommitModelResponse>(
            GitHubEndpoints.RepoGitCommits,
            GitObjectGenerator.CreateCommit(ScratchTitle(headBranch), treeSha, [mainSha]),
            TestRepoParam());
        commit.ShouldHaveStatusCode(HttpStatusCode.Created);

        return commit.Data!.Sha;
    }

    private static string ScratchTitle(string branch) => $"scratch {branch}";

    private async Task<string> CreateScratchBlobAsync(string headBranch)
    {
        var blob = await Post<CreateGitBlobModelRequest, GitShaModelResponse>(
            GitHubEndpoints.RepoGitBlobs,
            GitObjectGenerator.CreateBlob(ScratchTitle(headBranch)),
            TestRepoParam());
        blob.ShouldHaveStatusCode(HttpStatusCode.Created);

        return blob.Data!.Sha;
    }

    private async Task<string> CreateScratchTreeAsync(string baseTreeSha, string blobSha)
    {
        var tree = await Post<CreateGitTreeModelRequest, GitShaModelResponse>(
            GitHubEndpoints.RepoGitTrees,
            GitObjectGenerator.CreateTree(baseTreeSha, ScratchFileName, blobSha),
            TestRepoParam());
        tree.ShouldHaveStatusCode(HttpStatusCode.Created);

        return tree.Data!.Sha;
    }

    private async Task CreateScratchRefsAsync(string headBranch, string baseBranch, string commitSha, string mainSha)
    {
        var head = await Post<CreateGitRefModelRequest, GitRefModelResponse>(
            GitHubEndpoints.RepoGitRefs,
            GitRefGenerator.Create($"{GitHubEndpoints.RefsHeadsPrefix}{headBranch}", commitSha),
            TestRepoParam());
        head.ShouldHaveStatusCode(HttpStatusCode.Created);

        var baseRef = await Post<CreateGitRefModelRequest, GitRefModelResponse>(
            GitHubEndpoints.RepoGitRefs,
            GitRefGenerator.Create($"{GitHubEndpoints.RefsHeadsPrefix}{baseBranch}", mainSha),
            TestRepoParam());
        baseRef.ShouldHaveStatusCode(HttpStatusCode.Created);
    }

    private async Task<PullRequestModelResponse> CreatePullRequestForScratchAsync(string title, string headBranch, string baseBranch)
    {
        var pullRequest = await Post<CreatePullRequestModelRequest, PullRequestModelResponse>(
            GitHubEndpoints.RepoPullRequests,
            PullRequestGenerator.Create(title, headBranch, baseBranch),
            TestRepoParam());
        pullRequest.ShouldHaveStatusCode(HttpStatusCode.Created);

        return pullRequest.Data
            ?? throw new InvalidOperationException("PR create returned 201 without a body");
    }

    protected Task CleanupPullRequestAsync(int? pullNumber, string headBranch, string baseBranch) =>
        _cleanup.CleanupPullRequestAsync(pullNumber, headBranch, baseBranch);

    protected static (string Owner, string Repo) ParseRepo() =>
        GitHubParamHelper.ParseRepo(TestConfig.GitHubTestRepo);

    protected async Task<RestResponse> ExecuteWithAuthorization(
        string endpoint, string? authorization, List<RequestDictionaryModel>? additionalParams = null)
    {
        var request = new RestRequest(endpoint, Method.Get) { RequestFormat = DataFormat.Json };

        if (authorization is not null)
        {
            request.AddHeader(AuthorizationHeader, authorization);
        }

        if (additionalParams is not null)
        {
            AddParams(request, additionalParams);
        }

        return await Client.ExecuteAsync(request);
    }
}