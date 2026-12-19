using Core.Config;
using Core.Generators;
using Core.Generators.GitHub;
using Core.Helpers;
using Core.Helpers.GitHub;
using Core.Models.GitHub;
using Core.Models.Generic;
using FluentAssertions;
using Microsoft.Playwright;
using NUnit.Framework.Interfaces;
using System.Net;
using System.Text.Json;
using Ui.Helpers;
using Cookie = Microsoft.Playwright.Cookie;

namespace Ui.Github.Tests.Support;

public abstract class GitHubUiTestBase
{
    private const string ScratchBranchPrefix = "ui-scratch-";
    private const string ScratchBaseBranchPrefix = "ui-scratch-base-";
    private const string UiArtifactsFolderName = "ui-artifacts";
    internal const string ScratchFileName = "ui-scratch.txt";

    // Playwright storageState / device-trust JSON schema keys — Playwright's own wire
    // contract, exempt from Core JsonFields (not our domain; shared by both file readers)
    private const string CookiesProperty = "cookies";
    private const string ExpiresProperty = "expires";
    private const string SameSiteProperty = "sameSite";
    private const string NameProperty = "name";
    private const string ValueProperty = "value";
    private const string DomainProperty = "domain";
    private const string PathProperty = "path";
    private const string HttpOnlyProperty = "httpOnly";
    private const string SecureProperty = "secure";

    private IPlaywright? _playwright;
    private IBrowser? _browser;
    private IBrowserContext? _context;
    private IPage? _page;
    private BrowserPlaywright? _browserWrapper;

    protected UiSandboxCleanupHelper Cleanup { get; } = new();

    protected IBrowserContext Context => _context
        ?? throw new InvalidOperationException("Context not initialized — OpenContextAsync has not run");
    internal BrowserPlaywright Browser => _browserWrapper
        ?? throw new InvalidOperationException("Browser wrapper not initialized — OpenContextAsync has not run");

    protected virtual bool IsStorageStateEnabled => true;

    [OneTimeSetUp]
    public async Task LaunchBrowserAsync()
    {
        _playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        _browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
        {
            Headless = TestConfig.IsUiHeadless
        });
    }

    // Cookies that actually authenticate the session — the long-lived tracking cookies
    // (datadome, _octo, logged_in) stay valid long after these expire
    private static readonly string[] AuthCookieNames = ["user_session", "__Host-user_session_same_site"];

    private static void EnsureStorageStateFreshness(string storageStatePath)
    {
        using var document = JsonDocument.Parse(System.IO.File.ReadAllText(storageStatePath));
        if (!document.RootElement.TryGetProperty(CookiesProperty, out var cookies)
            || cookies.ValueKind is not JsonValueKind.Array)
        {
            return;
        }

        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        // One expired session cookie defeats the whole state even when every other cookie is
        // still valid — fail here with the refresh hint instead of letting each test die
        // later on the wrong screen (Rules/ui-testing.md → Auth)
        var expiredAuthCookies = cookies.EnumerateArray()
            .Where(cookie => cookie.TryGetProperty(NameProperty, out var name)
                && name.ValueKind is JsonValueKind.String
                && AuthCookieNames.Contains(name.GetString() ?? string.Empty)
                && cookie.TryGetProperty(ExpiresProperty, out var expires)
                && expires.ValueKind is JsonValueKind.Number
                && expires.GetDouble() > 0
                && expires.GetDouble() < now)
            .Select(cookie => cookie.GetProperty(NameProperty).GetString() ?? string.Empty)
            .ToList();

        if (expiredAuthCookies.Count > 0)
        {
            throw new InvalidOperationException(
                $"storageState auth cookie expired ({string.Join(", ", expiredAuthCookies)}) in {storageStatePath} — refresh is human-assisted while LoginSignInTests is [Ignore]d (Rules/ui-testing.md → Auth)");
        }
        var expirations = cookies.EnumerateArray()
            .Where(cookie => cookie.TryGetProperty(ExpiresProperty, out var expires)
                && expires.ValueKind is JsonValueKind.Number
                && expires.GetDouble() > 0)
            .Select(cookie => cookie.GetProperty(ExpiresProperty).GetDouble())
            .ToList();

        if (expirations.Count > 0 && expirations.All(expiration => expiration < now))
        {
            throw new InvalidOperationException(
                $"storageState is fully expired ({storageStatePath}) — refresh is human-assisted while LoginSignInTests is [Ignore]d (Rules/ui-testing.md → Auth)");
        }
    }

    // An expired-but-present state passes the exists-check and fails every test later on
    // the wrong screen — validate freshness up front and fail with the refresh hint
    [SetUp]
    public async Task OpenContextAsync()
    {
        var storageState = IsStorageStateEnabled ? ResolveStorageStatePath() : null;

        // Missing state must fail here with the real reason — otherwise the test silently
        // continues anonymous and fails much later on the wrong screen
        if (storageState is not null && !System.IO.File.Exists(storageState))
        {
            throw new InvalidOperationException(
                $"storageState file not found: {storageState} — refresh is human-assisted while LoginSignInTests is [Ignore]d (Rules/ui-testing.md → Auth)");
        }

        if (storageState is not null)
        {
            EnsureStorageStateFreshness(storageState);
        }

        _context = await _browser!.NewContextAsync(new BrowserNewContextOptions
        {
            StorageStatePath = storageState,
            ViewportSize = new ViewportSize { Width = UiViewport.Width, Height = UiViewport.Height }
        });

        await InjectDeviceTrustCookiesAsync();
        await StartTracingIfEnabledAsync();

        _page = await _context.NewPageAsync();
        await _page.BringToFrontAsync();
        _page.SetDefaultTimeout(UiTimeout.UiTimeoutMs);
        _page.SetDefaultNavigationTimeout(UiTimeout.UiTimeoutMs);
        _browserWrapper = new BrowserPlaywright(_page);
    }

    // Credential-entry tests (IsStorageStateEnabled = false) must not record traces:
    // DOM snapshots and network captures would persist the typed password in ui-artifacts/*.zip
    private async Task StartTracingIfEnabledAsync()
    {
        if (IsStorageStateEnabled)
        {
            await _context!.Tracing.StartAsync(new TracingStartOptions
            {
                Screenshots = true,
                Snapshots = true
            });
        }
    }

    [TearDown]
    public async Task CloseContextAsync()
    {
        if (_context is null)
        {
            return;
        }

        var isFailed = TestContext.CurrentContext.Result.Outcome.Status == TestStatus.Failed;

        if (isFailed && IsStorageStateEnabled)
        {
            await CaptureFailureArtifactsAsync();
        }
        else if (IsStorageStateEnabled)
        {
            await _context.Tracing.StopAsync();
        }

        await _context.CloseAsync();
        _context = null;
        _page = null;
        _browserWrapper = null;
    }

    // Credential-entry tests (IsStorageStateEnabled = false) must not persist screenshots
    // either — the typed e-mail would stay visible in ui-artifacts/*.png
    private async Task CaptureFailureArtifactsAsync()
    {
        var artifacts = ResolveArtifactsDirectory();
        var failedName = ArtifactNamingHelper.SanitizeFileName(TestContext.CurrentContext.Test.Name);
        await _page!.ScreenshotAsync(new PageScreenshotOptions
        {
            Path = Path.Combine(artifacts, $"{failedName}.png"),
            FullPage = true
        });
        await _context!.Tracing.StopAsync(new TracingStopOptions
        {
            Path = Path.Combine(artifacts, $"{failedName}.zip")
        });
    }

    protected async Task SaveStorageStateAsync()
    {
        var stateFile = new FileInfo(ResolveStorageStatePath());
        stateFile.Directory?.Create();
        await Context.StorageStateAsync(new BrowserContextStorageStateOptions
        {
            Path = stateFile.FullName
        });
    }

    protected static List<RequestDictionaryModel> UiSandboxRepoParams()
    {
        var (owner, repo) = GitHubParamHelper.ParseRepo(TestConfig.UiTestRepo);

        return GitHubParamHelper.RepoParam(owner, repo);
    }

    protected async Task<int> CreateIssueViaApiAsync(List<int> createdIssueNumbers, bool isClosed = false, string? title = null)
    {
        title ??= DataGenerator.RandomTitle("API setup");
        var created = await Cleanup.Post<CreateIssueModelRequest, IssueModelResponse>(
            GitHubEndpoints.RepoIssues,
            IssueGenerator.CreateWithTitle(title),
            UiSandboxRepoParams());
        created.ShouldHaveStatusCode(HttpStatusCode.Created);
        var issueNumber = created.Data!.Number;
        createdIssueNumbers.Add(issueNumber);

        if (isClosed)
        {
            await Cleanup.CleanupIssueAsync(issueNumber);
        }

        return issueNumber;
    }

    // The UI never exposes the comment id, but cleanup deletes by id — read it back via API before
    // the assert (register-then-assert), polling over the read-after-write indexing lag
    protected async Task RegisterCommentIdAsync(int issueNumber, string body, List<long> createdCommentIds)
    {
        var found = await WaitHelper.WaitUntilAsync(
            async () =>
            {
                var response = await Cleanup.Get<List<CommentModelResponse>>(
                    GitHubEndpoints.RepoIssueComments,
                    [.. UiSandboxRepoParams(), .. GitHubParamHelper.IssueNumberParam(issueNumber)]);

                return response.Data?.FirstOrDefault(comment => comment.Body == body);
            },
            comment => comment is not null);

        found.LastValue.Should().NotBeNull(
            $"comment must be readable via API for cleanup (attempts={found.Attempts}, elapsed={found.Elapsed})");
        createdCommentIds.Add(found.LastValue!.Id);
    }

    // A redirect can succeed while the URL parse still fails — read the issue back by its
    // unique title and register it BEFORE the caller's assert so the resource never leaks
    protected async Task RegisterIssueByTitleAsync(string title, List<int> createdIssueNumbers)
    {
        var found = await WaitHelper.WaitUntilAsync(
            async () =>
            {
                var response = await Cleanup.Get<List<IssueModelResponse>>(
                    GitHubEndpoints.RepoIssues,
                    [.. UiSandboxRepoParams(), .. GitHubParamHelper.StateParam(GitHubEndpoints.StateAll)]);

                return response.Data?.FirstOrDefault(issue => issue.Title == title);
            },
            issue => issue is not null);

        found.LastValue.Should().NotBeNull(
            $"issue must be readable via API for cleanup (attempts={found.Attempts}, elapsed={found.Elapsed})");
        createdIssueNumbers.Add(found.LastValue!.Number);
    }

    // Same register-then-assert fallback for UI-created PRs: the head/base branches are known
    // from the setup, only the number must be read back from the API
    protected async Task RegisterPullByTitleAsync(
        string title,
        string headBranch,
        string baseBranch,
        List<(int Number, string HeadBranch, string BaseBranch)> createdPullRequests)
    {
        var found = await WaitHelper.WaitUntilAsync(
            async () =>
            {
                var response = await Cleanup.Get<List<PullRequestModelResponse>>(
                    GitHubEndpoints.RepoPullRequests,
                    [.. UiSandboxRepoParams(), .. GitHubParamHelper.StateParam(GitHubEndpoints.StateAll)]);

                return response.Data?.FirstOrDefault(pull => pull.Title == title);
            },
            pull => pull is not null);

        found.LastValue.Should().NotBeNull(
            $"pull request must be readable via API for cleanup (attempts={found.Attempts}, elapsed={found.Elapsed})");
        createdPullRequests.Add((found.LastValue!.Number, headBranch, baseBranch));
    }

    // The empty-state tests assert data preconditions: a leftover open issue (leaked by an
    // earlier failed register) turns them red — close leftovers before the UI assertion.
    // Hazard: this closes EVERY open sandbox issue — safe at NumberOfTestWorkers=1, but a
    // fixture-parallel pass (nightly 8) can close another fixture's live issue mid-assert
    protected async Task CloseAllOpenIssuesAsync()
    {
        var response = await Cleanup.Get<List<IssueModelResponse>>(
            GitHubEndpoints.RepoIssues,
            [.. UiSandboxRepoParams(), .. GitHubParamHelper.StateParam(GitHubEndpoints.StateOpen)]);
        response.ShouldHaveStatusCode(HttpStatusCode.OK);

        foreach (var issue in response.Data ?? [])
        {
            await Cleanup.CleanupIssueAsync(issue.Number);
        }
    }

    // Symmetric precondition restore for the PR empty state; CleanupPullRequestAsync also
    // removes the head/base branches the leftover PR dragged along.
    // Hazard: closes EVERY open sandbox PR — same fixture-parallel caveat as issues above
    protected async Task CloseAllOpenPullRequestsAsync()
    {
        var response = await Cleanup.Get<List<PullRequestModelResponse>>(
            GitHubEndpoints.RepoPullRequests,
            [.. UiSandboxRepoParams(), .. GitHubParamHelper.StateParam(GitHubEndpoints.StateOpen)]);
        response.ShouldHaveStatusCode(HttpStatusCode.OK);

        foreach (var pullRequest in response.Data ?? [])
        {
            await Cleanup.CleanupPullRequestAsync(
                pullRequest.Number, pullRequest.Head.Ref, pullRequest.Base.Ref);
        }
    }

    protected async Task<WaitResult<bool>> WaitForIssueLabelAsync(int issueNumber, string labelName, bool hasLabel) =>
        await WaitHelper.WaitUntilAsync(
            async () =>
            {
                var response = await Cleanup.Get<IssueModelResponse>(
                    GitHubEndpoints.RepoIssueById,
                    [.. UiSandboxRepoParams(), .. GitHubParamHelper.IssueNumberParam(issueNumber)]);
                var isLabelPresent = response.Data?.Labels?.Any(label => label.Name == labelName) is true;

                return isLabelPresent == hasLabel;
            },
            matches => matches);

    protected async Task<string> CreateBranchViaApiAsync(string branchName, List<string> createdBranches)
    {
        var mainSha = await ResolveUiSandboxMainShaAsync();
        var created = await Cleanup.Post<CreateGitRefModelRequest, GitRefModelResponse>(
            GitHubEndpoints.RepoGitRefs,
            GitRefGenerator.Create($"{GitHubEndpoints.RefsHeadsPrefix}{branchName}", mainSha),
            UiSandboxRepoParams());
        created.ShouldHaveStatusCode(HttpStatusCode.Created);
        createdBranches.Add(branchName);

        return created.Data!.Ref;
    }

    protected async Task<string> CreateFolderBranchViaApiAsync(string branchName, string folderName, List<string> createdBranches)
    {
        var mainSha = await ResolveUiSandboxMainShaAsync();
        var commitSha = await CreateScratchCommitViaApiAsync(mainSha, $"{folderName}/{ScratchFileName}");
        await CreateBranchRefViaApiAsync(branchName, commitSha, createdBranches);

        return branchName;
    }

    protected async Task<int> ResolveNonExistentIssueNumberAsync()
    {
        var response = await Cleanup.Get<List<IssueModelResponse>>(
            GitHubEndpoints.RepoIssues,
            [.. UiSandboxRepoParams(), .. GitHubParamHelper.StateParam(GitHubEndpoints.StateAll)]);
        response.ShouldHaveStatusCode(HttpStatusCode.OK);

        // A pristine sandbox has no issues to derive the id from — 0 is always invalid
        if (response.Data is null || response.Data.Count == 0)
        {
            return GitHubEndpoints.NonExistentStaticId;
        }

        return response.Data.Max(issue => issue.Number) + GitHubEndpoints.NonExistentIdOffset;
    }

    protected async Task<int> ResolveNonExistentPullNumberAsync()
    {
        var response = await Cleanup.Get<List<PullRequestModelResponse>>(
            GitHubEndpoints.RepoPullRequests,
            [.. UiSandboxRepoParams(), .. GitHubParamHelper.StateParam(GitHubEndpoints.StateAll)]);
        response.ShouldHaveStatusCode(HttpStatusCode.OK);

        // A pristine sandbox has no pull requests to derive the id from — 0 is always invalid
        if (response.Data is null || response.Data.Count == 0)
        {
            return GitHubEndpoints.NonExistentStaticId;
        }

        return response.Data.Max(pull => pull.Number) + GitHubEndpoints.NonExistentIdOffset;
    }

    protected async Task<(string HeadBranch, string BaseBranch)> CreateDivergentBranchesViaApiAsync(List<string> createdBranches)
    {
        var headBranch = $"{ScratchBranchPrefix}{DataGenerator.RandomString(TestDataConstants.RandomNameLength)}";
        var baseBranch = $"{ScratchBaseBranchPrefix}{DataGenerator.RandomString(TestDataConstants.RandomNameLength)}";
        var mainSha = await ResolveUiSandboxMainShaAsync();
        var commitSha = await CreateScratchCommitViaApiAsync(mainSha);
        await CreateBranchRefViaApiAsync(headBranch, commitSha, createdBranches);
        await CreateBranchRefViaApiAsync(baseBranch, mainSha, createdBranches);

        return (headBranch, baseBranch);
    }

    // Deliberate parallel of GitHubTestBase.CreateScratchPullRequestAsync: this pipeline writes
    // gredjapl/ui-sandbox with GITHUB_UI_PAT, Core's targets Gredja/AiTest with GITHUB_PAT —
    // different repos and credentials, so the two cannot share one implementation
    protected async Task<(int Number, string HeadBranch, string BaseBranch)> CreateScratchPullRequestViaApiAsync(
        string title,
        List<(int Number, string HeadBranch, string BaseBranch)> createdPullRequests,
        List<string> createdBranches)
    {
        var (headBranch, baseBranch) = await CreateDivergentBranchesViaApiAsync(createdBranches);
        var pullRequest = await Cleanup.Post<CreatePullRequestModelRequest, PullRequestModelResponse>(
            GitHubEndpoints.RepoPullRequests,
            PullRequestGenerator.Create(title, headBranch, baseBranch),
            UiSandboxRepoParams());
        pullRequest.ShouldHaveStatusCode(HttpStatusCode.Created);

        var createdPull = pullRequest.Data
            ?? throw new InvalidOperationException("PR create returned 201 without a body");
        createdPullRequests.Add((createdPull.Number, headBranch, baseBranch));

        return (createdPull.Number, headBranch, baseBranch);
    }

    protected async Task ClosePullRequestViaApiAsync(int pullNumber)
    {
        var closed = await Cleanup.Patch<UpdatePullRequestModelRequest, PullRequestModelResponse>(
            GitHubEndpoints.RepoPullRequestById,
            PullRequestGenerator.Close(),
            [.. UiSandboxRepoParams(), .. GitHubParamHelper.PullRequestNumberParam(pullNumber)]);
        closed.ShouldHaveStatusCode(HttpStatusCode.OK);
    }

    private async Task<string> ResolveUiSandboxMainShaAsync()
    {
        var mainBranch = await Cleanup.Get<BranchModelResponse>(
            GitHubEndpoints.RepoBranchByName,
            [.. UiSandboxRepoParams(), .. GitHubParamHelper.BranchNameParam(GitHubEndpoints.DefaultBranch)]);
        mainBranch.ShouldHaveStatusCode(HttpStatusCode.OK);

        return mainBranch.Data!.Commit.Sha;
    }

    private async Task<string> CreateScratchCommitViaApiAsync(string mainSha, string treePath = ScratchFileName)
    {
        var mainCommit = await Cleanup.Get<GitCommitModelResponse>(
            GitHubEndpoints.RepoGitCommitsById,
            [.. UiSandboxRepoParams(), .. GitHubParamHelper.GitCommitParam(mainSha)]);
        mainCommit.ShouldHaveStatusCode(HttpStatusCode.OK);

        var blob = await Cleanup.Post<CreateGitBlobModelRequest, GitShaModelResponse>(
            GitHubEndpoints.RepoGitBlobs,
            GitObjectGenerator.CreateBlob($"ui scratch {DataGenerator.RandomString(TestDataConstants.RandomNameLength)}"),
            UiSandboxRepoParams());
        blob.ShouldHaveStatusCode(HttpStatusCode.Created);

        var tree = await Cleanup.Post<CreateGitTreeModelRequest, GitShaModelResponse>(
            GitHubEndpoints.RepoGitTrees,
            GitObjectGenerator.CreateTree(mainCommit.Data!.Tree.Sha, treePath, blob.Data!.Sha),
            UiSandboxRepoParams());
        tree.ShouldHaveStatusCode(HttpStatusCode.Created);

        var commit = await Cleanup.Post<CreateGitCommitModelRequest, GitCommitModelResponse>(
            GitHubEndpoints.RepoGitCommits,
            GitObjectGenerator.CreateCommit($"ui scratch {DataGenerator.RandomString(TestDataConstants.RandomNameLength)}", tree.Data!.Sha, [mainSha]),
            UiSandboxRepoParams());
        commit.ShouldHaveStatusCode(HttpStatusCode.Created);

        return commit.Data!.Sha;
    }

    private async Task CreateBranchRefViaApiAsync(string branchName, string sha, List<string> createdBranches)
    {
        var created = await Cleanup.Post<CreateGitRefModelRequest, GitRefModelResponse>(
            GitHubEndpoints.RepoGitRefs,
            GitRefGenerator.Create($"{GitHubEndpoints.RefsHeadsPrefix}{branchName}", sha),
            UiSandboxRepoParams());
        created.ShouldHaveStatusCode(HttpStatusCode.Created);
        createdBranches.Add(branchName);
    }

    // storageState and artifacts are resolved against the repository root so relative
    // config values work from bin/Debug output directories
    private static string ResolveStorageStatePath()
    {
        var statePath = TestConfig.UiStatePath;

        return Path.IsPathRooted(statePath)
            ? statePath
            : Path.Combine(ResolveRepositoryRoot(), statePath);
    }

    // Device-trust cookies (GitHub sessions/verified-device wall) live in a separate
    // storage-state file, exported once after a human completes the email verification.
    // They are injected into EVERY context — including the anonymous login/logout tests,
    // which must not carry the shared session but DO need the trusted-device identity.
    private async Task InjectDeviceTrustCookiesAsync()
    {
        var trustPath = ResolveDeviceTrustPath();
        if (!System.IO.File.Exists(trustPath))
        {
            return;
        }

        using var document = JsonDocument.Parse(await System.IO.File.ReadAllTextAsync(trustPath));
        var cookies = new List<Cookie>();
        foreach (var element in document.RootElement.GetProperty(CookiesProperty).EnumerateArray())
        {
            cookies.Add(ReadPlaywrightCookie(element));
        }

        await Context.AddCookiesAsync([.. cookies]);
    }

    private static Cookie ReadPlaywrightCookie(JsonElement element)
    {
        float? expires = element.TryGetProperty(ExpiresProperty, out var expiresElement) && expiresElement.GetSingle() > 0
            ? expiresElement.GetSingle()
            : null;
        SameSiteAttribute? sameSite = element.TryGetProperty(SameSiteProperty, out var sameSiteElement)
            && Enum.TryParse<SameSiteAttribute>(sameSiteElement.GetString(), out var parsedSameSite)
            ? parsedSameSite
            : null;

        return new Cookie
        {
            Name = element.GetProperty(NameProperty).GetString() ?? string.Empty,
            Value = element.GetProperty(ValueProperty).GetString() ?? string.Empty,
            Domain = element.GetProperty(DomainProperty).GetString() ?? string.Empty,
            Path = element.GetProperty(PathProperty).GetString() ?? "/",
            Expires = expires,
            HttpOnly = element.TryGetProperty(HttpOnlyProperty, out var httpOnly) && httpOnly.GetBoolean(),
            Secure = element.TryGetProperty(SecureProperty, out var secure) && secure.GetBoolean(),
            SameSite = sameSite
        };
    }

    private static string ResolveDeviceTrustPath()
    {
        const string RelativeTrustPath = ".auth/github-device-trust.json";

        return Path.IsPathRooted(RelativeTrustPath)
            ? RelativeTrustPath
            : Path.Combine(ResolveRepositoryRoot(), RelativeTrustPath);
    }

    private static string ResolveArtifactsDirectory()
    {
        var directory = Path.Combine(ResolveRepositoryRoot(), TestConfig.ResultsDirName, UiArtifactsFolderName);
        Directory.CreateDirectory(directory);

        return directory;
    }

    private static string ResolveRepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !System.IO.File.Exists(Path.Combine(dir.FullName, TestConfig.SolutionFileName)))
        {
            dir = dir.Parent;
        }

        if (dir is null)
        {
            throw new InvalidOperationException(
                $"repository root ({TestConfig.SolutionFileName}) not found from {AppContext.BaseDirectory}");
        }

        return dir.FullName;
    }

    [OneTimeTearDown]
    public async Task CloseBrowserAsync()
    {
        if (_browser is not null)
        {
            await _browser.CloseAsync();
        }

        _playwright?.Dispose();
    }
}
