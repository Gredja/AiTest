using System.Collections.Specialized;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Core.Config;
using Core.Helpers;
using Core.Helpers.GitHub;
using FluentAssertions;
using RestSharp;

namespace Api.CoreHelpers;

[TestFixture]
[AllureNUnit]
[Category("Core")]
public class GitHubTestBaseTests
{
    private const int CreatedPullNumber = 77;
    private const long StaleInvitationId = 101;
    private const long OtherInvitationId = 102;
    private const string SentinelAuthorization = "Bearer offline-sentinel";
    private const string ScratchPullTitle = "scratch pull title";
    private const string ProbeEndpoint = "probe";
    private const string MainSha = "1111111111111111111111111111111111111111";
    private const string TreeSha = "2222222222222222222222222222222222222222";
    private const string BlobSha = "3333333333333333333333333333333333333333";
    private const string NewTreeSha = "4444444444444444444444444444444444444444";
    private const string CommitSha = "5555555555555555555555555555555555555555";
    private const string HeadBranchPrefix = "audit-";
    private const string BaseBranchPrefix = "audit-base-";

    private static readonly string BranchJson = JsonSerializer.Serialize(new
    {
        name = "main",
        commit = new { sha = MainSha, url = "https://example.test/commit" }
    });
    private static readonly string CommitJson = JsonSerializer.Serialize(new
    {
        sha = MainSha,
        tree = new { sha = TreeSha }
    });
    private static readonly string BlobJson = JsonSerializer.Serialize(new { sha = BlobSha });
    private static readonly string TreeJson = JsonSerializer.Serialize(new { sha = NewTreeSha });
    private static readonly string NewCommitJson = JsonSerializer.Serialize(new
    {
        sha = CommitSha,
        tree = new { sha = NewTreeSha }
    });
    private static readonly string RefJson = JsonSerializer.Serialize(new
    {
        @ref = "refs/heads/scratch",
        @object = new { sha = CommitSha, type = "commit" }
    });
    private static readonly string PullJson = JsonSerializer.Serialize(new
    {
        id = 10,
        number = CreatedPullNumber,
        title = "scratch pull",
        state = "open"
    });
    private static readonly string IssueJson = JsonSerializer.Serialize(new
    {
        id = 11,
        number = 5,
        title = "scratch issue",
        state = "open"
    });
    private const string NotFoundJson = """{"message":"Not Found"}""";

    private HttpListener _listener;
    private int _port;
    private readonly List<(string Method, string Url, string Body)> _requests = [];
    private NameValueCollection _lastHeaders = new();
    private string _invitationsJson = "[]";
    private string _collaboratorsJson = "[]";
    private HttpStatusCode _invitationsStatus = HttpStatusCode.OK;
    private HttpStatusCode _collaboratorsStatus = HttpStatusCode.OK;
    private HttpStatusCode _collaboratorDeleteStatus = HttpStatusCode.NoContent;
    private HttpStatusCode _branchStatus = HttpStatusCode.OK;
    private HttpStatusCode _commitGetStatus = HttpStatusCode.OK;
    private HttpStatusCode _blobPostStatus = HttpStatusCode.Created;
    private HttpStatusCode _commitPostStatus = HttpStatusCode.Created;
    private int _refPostCount;
    private int _refPostFailIndex;
    private HttpStatusCode _pullCreateStatus = HttpStatusCode.Created;
    private string _pullCreateBody = PullJson;

    private sealed class TestableGitHubTestBase : GitHubTestBase
    {
        public void UseLocal(Uri baseUri) => Client = new RestClient(baseUri);

        public List<RequestDictionaryModel> TestRepoParamLocal() => TestRepoParam();

        public string RateLimitHeaderValueLocal(RestResponse response, string headerName) =>
            RateLimitHeaderValue(response, headerName);

        public Task NormalizePendingCollaboratorInvitationsLocal() =>
            NormalizePendingCollaboratorInvitationsAsync();

        public Task RemoveAcceptedCollaboratorLocal() => RemoveAcceptedCollaboratorAsync();

        public Task<string> ResolveDefaultBranchShaLocal() => ResolveDefaultBranchShaAsync();

        public Task<string> ResolveDefaultTreeShaLocal() => ResolveDefaultTreeShaAsync();

        public Task<(int Number, string HeadBranch, string BaseBranch)> CreateScratchPullRequestLocal(string title) =>
            CreateScratchPullRequestAsync(title);

        public Task<RestResponse> ExecuteWithAuthorizationLocal(
            string endpoint,
            string? authorization,
            List<RequestDictionaryModel>? additionalParams = null) =>
            ExecuteWithAuthorization(endpoint, authorization, additionalParams);

        public bool IsTopicNameLocal(string topicName) => TopicNamePattern.IsMatch(topicName);
    }

    [SetUp]
    public void StartListener()
    {
        _port = GetFreePort();
        _requests.Clear();
        _lastHeaders = new NameValueCollection();
        _invitationsJson = "[]";
        _collaboratorsJson = "[]";
        _invitationsStatus = HttpStatusCode.OK;
        _collaboratorsStatus = HttpStatusCode.OK;
        _collaboratorDeleteStatus = HttpStatusCode.NoContent;
        _branchStatus = HttpStatusCode.OK;
        _commitGetStatus = HttpStatusCode.OK;
        _blobPostStatus = HttpStatusCode.Created;
        _commitPostStatus = HttpStatusCode.Created;
        _refPostCount = 0;
        _refPostFailIndex = 0;
        _pullCreateStatus = HttpStatusCode.Created;
        _pullCreateBody = PullJson;
        _listener = new HttpListener();
        _listener.Prefixes.Add($"http://127.0.0.1:{_port}/");
        _listener.Start();
        _ = RespondLoopAsync();
    }

    [TearDown]
    public void StopListener() => _listener.Close();

    [Test]
    [Description("TopicNamePattern matches the GitHub lowercase topic format and rejects anything else")]
    [Category("Regression")]
    public void TopicNamePattern_LowercaseTopic_RejectsInvalidNames()
    {
        var testBase = CreateTestBase();

        testBase.IsTopicNameLocal("api-v2").Should().BeTrue();
        testBase.IsTopicNameLocal("API Topic").Should().BeFalse();
        testBase.IsTopicNameLocal("topic/with-slash").Should().BeFalse();
    }

    [Test]
    [Description("TestRepoParam splits the configured repository into owner and repo URL segments")]
    [Category("Regression")]
    public void TestRepoParam_ReturnsOwnerAndRepoUrlSegments()
    {
        var testBase = CreateTestBase();

        var parameters = testBase.TestRepoParamLocal();

        var (owner, repo) = GitHubParamHelper.ParseRepo(TestConfig.GitHubTestRepo);
        parameters.Should().HaveCount(2);
        parameters[0].Type.Should().Be(ParamType.UrlSegment);
        parameters[0].Key.Should().Be(GitHubEndpoints.OwnerPlaceholder);
        parameters[0].Value.Should().Be(owner);
        parameters[1].Type.Should().Be(ParamType.UrlSegment);
        parameters[1].Key.Should().Be(GitHubEndpoints.RepoPlaceholder);
        parameters[1].Value.Should().Be(repo);
    }

    [Test]
    [Description("RateLimitHeaderValue returns the value of an existing response header")]
    [Category("Regression")]
    public void RateLimitHeaderValue_HeaderPresent_ReturnsValue()
    {
        var testBase = CreateTestBase();
        var response = new RestResponse
        {
            Headers = [new HeaderParameter(GitHubHeaders.RateLimitRemaining, "42")]
        };

        var value = testBase.RateLimitHeaderValueLocal(response, GitHubHeaders.RateLimitRemaining);

        value.Should().Be("42");
    }

    [Test]
    [Description("RateLimitHeaderValue returns an empty string for a missing header")]
    [Category("Regression")]
    public void RateLimitHeaderValue_HeaderMissing_ReturnsEmpty()
    {
        var testBase = CreateTestBase();
        var response = new RestResponse { Headers = [] };

        var value = testBase.RateLimitHeaderValueLocal(response, GitHubHeaders.RateLimitRemaining);

        value.Should().BeEmpty();
    }

    [Test]
    [Description("RateLimitHeaderValue returns an empty string when the response has no headers")]
    [Category("Regression")]
    public void RateLimitHeaderValue_NullHeaders_ReturnsEmpty()
    {
        var testBase = CreateTestBase();
        var response = new RestResponse { Headers = null };

        var value = testBase.RateLimitHeaderValueLocal(response, GitHubHeaders.RateLimitRemaining);

        value.Should().BeEmpty();
    }

    [Test]
    [Description("Pending invitations for the collaborator user are revoked, other invitations stay")]
    [Category("Regression")]
    public async Task NormalizePendingCollaboratorInvitations_StaleInvitation_RevokesOnlyMatching()
    {
        _invitationsJson = JsonSerializer.Serialize(new[]
        {
            new
            {
                id = StaleInvitationId,
                invitee = new { login = TestConfig.GitHubCollaboratorUser },
                inviter = new { login = "inviter" }
            },
            new
            {
                id = OtherInvitationId,
                invitee = new { login = "other-user" },
                inviter = new { login = "inviter" }
            }
        });
        var testBase = CreateTestBase();
        PointCleanupHelperAtLoopback(testBase);

        await testBase.NormalizePendingCollaboratorInvitationsLocal();

        var deletes = _requests.Where(request => request.Method == "DELETE").ToList();
        deletes.Should().ContainSingle();
        Uri.UnescapeDataString(deletes[0].Url).Should().EndWith($"/invitations/{StaleInvitationId}");
    }

    [Test]
    [Description("An accepted collaborator membership is removed before the run")]
    [Category("Regression")]
    public async Task RemoveAcceptedCollaborator_CollaboratorPresent_RemovesThem()
    {
        _collaboratorsJson = JsonSerializer.Serialize(new[]
        {
            new { id = 1, login = TestConfig.GitHubCollaboratorUser }
        });
        var testBase = CreateTestBase();

        await testBase.RemoveAcceptedCollaboratorLocal();

        var deletes = _requests.Where(request => request.Method == "DELETE").ToList();
        deletes.Should().ContainSingle();
        Uri.UnescapeDataString(deletes[0].Url).Should().EndWith($"/collaborators/{TestConfig.GitHubCollaboratorUser}");
    }

    [Test]
    [Description("Without the collaborator user in the list no delete is sent")]
    [Category("Regression")]
    public async Task RemoveAcceptedCollaborator_CollaboratorAbsent_NoDelete()
    {
        _collaboratorsJson = JsonSerializer.Serialize(new[]
        {
            new { id = 1, login = "other-user" }
        });
        var testBase = CreateTestBase();

        await testBase.RemoveAcceptedCollaboratorLocal();

        _requests.Should().ContainSingle(request => request.Method == "GET");
    }

    [Test]
    [Description("ExecuteWithAuthorization sends the provided Authorization header")]
    [Category("Regression")]
    public async Task ExecuteWithAuthorization_WithAuthorization_SendsHeader()
    {
        var testBase = CreateTestBase();

        var response = await testBase.ExecuteWithAuthorizationLocal(ProbeEndpoint, SentinelAuthorization);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        _lastHeaders["Authorization"].Should().Be(SentinelAuthorization);
        _requests.Should().ContainSingle().Which.Url.Should().NotContain("?");
    }

    [Test]
    [Description("ExecuteWithAuthorization without an Authorization value omits the header and forwards params")]
    [Category("Regression")]
    public async Task ExecuteWithAuthorization_WithoutAuthorization_SendsParams()
    {
        var testBase = CreateTestBase();

        var response = await testBase.ExecuteWithAuthorizationLocal(
            ProbeEndpoint, null, [ParamHelper.Query("page", 2)]);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        _lastHeaders["Authorization"].Should().BeNull();
        _requests.Should().ContainSingle().Which.Url.Should().Contain("page=2");
    }

    [Test]
    [Description("ResolveDefaultBranchShaAsync returns the default-branch commit sha")]
    [Category("Regression")]
    public async Task ResolveDefaultBranchShaAsync_ReturnsCommitSha()
    {
        var testBase = CreateTestBase();

        var sha = await testBase.ResolveDefaultBranchShaLocal();

        sha.Should().Be(MainSha);
    }

    [Test]
    [Description("ResolveDefaultTreeShaAsync returns the tree sha of the default-branch commit")]
    [Category("Regression")]
    public async Task ResolveDefaultTreeShaAsync_ReturnsTreeSha()
    {
        var testBase = CreateTestBase();

        var sha = await testBase.ResolveDefaultTreeShaLocal();

        sha.Should().Be(TreeSha);
    }

    [Test]
    [Description("Scratch PR creation runs the full git chain and returns the pull tuple")]
    [Category("Regression")]
    public async Task CreateScratchPullRequestAsync_Succeeds_ReturnsPullTuple()
    {
        var testBase = CreateTestBase();
        PointCleanupHelperAtLoopback(testBase);

        var (number, headBranch, baseBranch) = await testBase.CreateScratchPullRequestLocal(ScratchPullTitle);

        number.Should().Be(CreatedPullNumber);
        headBranch.Should().StartWith(HeadBranchPrefix);
        baseBranch.Should().StartWith(BaseBranchPrefix);
        var steps = _requests.ConvertAll(
            request => $"{request.Method} {Uri.UnescapeDataString(request.Url)}");
        steps.Should().HaveCount(8);
        steps[0].Should().StartWith("GET ").And.Contain("/branches/main");
        steps[1].Should().StartWith("GET ").And.Contain("/git/commits/");
        steps[2].Should().StartWith("POST ").And.Contain("/git/blobs");
        steps[3].Should().StartWith("POST ").And.Contain("/git/trees");
        steps[4].Should().StartWith("POST ").And.EndWith("/git/commits");
        steps[5].Should().StartWith("POST ").And.Contain("/git/refs");
        steps[6].Should().StartWith("POST ").And.Contain("/git/refs");
        steps[7].Should().StartWith("POST ").And.Contain("/pulls");
        _requests.Should().NotContain(
            request => request.Method == "DELETE" || request.Method == "PATCH",
            "a successful chain must not run the failure-path cleanup");
        var refPosts = _requests
            .Where(request => request.Method == "POST" && request.Url.Contains("/git/refs", StringComparison.Ordinal))
            .ToList();
        refPosts.Should().HaveCount(2);
        refPosts[0].Body.Should().Contain(headBranch, "the head ref must point at the head branch");
        refPosts[1].Body.Should().Contain(baseBranch, "the base ref must point at the base branch");
        var commitPost = _requests.Single(
            request => request.Method == "POST" && request.Url.EndsWith("/git/commits", StringComparison.Ordinal));
        commitPost.Body.Should().Contain(headBranch, "the scratch commit message must name the head branch");
    }

    [Test]
    [Description("A failed pull create cleans up both scratch branches")]
    [Category("Negative")]
    public async Task CreateScratchPullRequestAsync_PullCreateFails_CleansUpBranches()
    {
        _pullCreateStatus = HttpStatusCode.InternalServerError;
        var testBase = CreateTestBase();
        PointCleanupHelperAtLoopback(testBase);

        var act = async () => await testBase.CreateScratchPullRequestLocal(ScratchPullTitle);

        await act.Should().ThrowAsync<AssertionException>();
        var deletes = _requests
            .Where(request => request.Method == "DELETE")
            .Select(request => Uri.UnescapeDataString(request.Url))
            .ToList();
        deletes.Should().HaveCount(2, "the failed pipeline must delete the head and base branches");
        deletes.Should().OnlyContain(url => url.Contains("/git/refs/heads/", StringComparison.Ordinal));
        deletes.Single(url => !url.Contains(BaseBranchPrefix, StringComparison.Ordinal))
            .Should().Contain(HeadBranchPrefix);
        deletes.Single(url => url.Contains(BaseBranchPrefix, StringComparison.Ordinal))
            .Should().Contain(BaseBranchPrefix);
        _requests.Should().NotContain(request => request.Method == "PATCH");
    }

    [Test]
    [Description("A 201 pull create without a body fails with InvalidOperationException")]
    [Category("Negative")]
    public async Task CreateScratchPullRequestAsync_PullCreateWithoutBody_ThrowsInvalidOperation()
    {
        _pullCreateBody = "null";
        var testBase = CreateTestBase();
        PointCleanupHelperAtLoopback(testBase);

        var act = async () => await testBase.CreateScratchPullRequestLocal(ScratchPullTitle);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Test]
    [Description("A failed invitation listing fails the pending-invitation normalize step")]
    [Category("Negative")]
    public async Task NormalizePendingCollaboratorInvitations_ListingFails_Throws()
    {
        _invitationsStatus = HttpStatusCode.InternalServerError;
        var testBase = CreateTestBase();

        var act = async () => await testBase.NormalizePendingCollaboratorInvitationsLocal();

        await act.Should().ThrowAsync<AssertionException>();
    }

    [Test]
    [Description("A failed collaborator listing fails the accepted-collaborator removal step")]
    [Category("Negative")]
    public async Task RemoveAcceptedCollaborator_ListingFails_Throws()
    {
        _collaboratorsStatus = HttpStatusCode.InternalServerError;
        var testBase = CreateTestBase();

        var act = async () => await testBase.RemoveAcceptedCollaboratorLocal();

        await act.Should().ThrowAsync<AssertionException>();
    }

    [Test]
    [Description("A mixed collaborator list still removes the accepted membership")]
    [Category("Regression")]
    public async Task RemoveAcceptedCollaborator_MixedList_RemovesMatchingEntry()
    {
        _collaboratorsJson = JsonSerializer.Serialize(new[]
        {
            new { id = 1, login = "other-user" },
            new { id = 2, login = TestConfig.GitHubCollaboratorUser }
        });
        var testBase = CreateTestBase();

        await testBase.RemoveAcceptedCollaboratorLocal();

        var deletes = _requests.Where(request => request.Method == "DELETE").ToList();
        deletes.Should().ContainSingle();
        Uri.UnescapeDataString(deletes[0].Url).Should().EndWith($"/collaborators/{TestConfig.GitHubCollaboratorUser}");
    }

    [Test]
    [Description("A collaborator removal that does not answer 204 fails the step")]
    [Category("Negative")]
    public async Task RemoveAcceptedCollaborator_DeleteUnexpectedStatus_Throws()
    {
        _collaboratorsJson = JsonSerializer.Serialize(new[]
        {
            new { id = 1, login = TestConfig.GitHubCollaboratorUser }
        });
        _collaboratorDeleteStatus = HttpStatusCode.OK;
        var testBase = CreateTestBase();

        var act = async () => await testBase.RemoveAcceptedCollaboratorLocal();

        await act.Should().ThrowAsync<AssertionException>();
    }

    [Test]
    [Description("A failed branch listing fails the default-branch sha resolution")]
    [Category("Negative")]
    public async Task ResolveDefaultBranchShaAsync_BranchListingFails_Throws()
    {
        _branchStatus = HttpStatusCode.InternalServerError;
        var testBase = CreateTestBase();

        var act = async () => await testBase.ResolveDefaultBranchShaLocal();

        await act.Should().ThrowAsync<AssertionException>();
    }

    [Test]
    [Description("A failed commit lookup fails the default-tree sha resolution")]
    [Category("Negative")]
    public async Task ResolveDefaultTreeShaAsync_CommitLookupFails_Throws()
    {
        _commitGetStatus = HttpStatusCode.InternalServerError;
        var testBase = CreateTestBase();

        var act = async () => await testBase.ResolveDefaultTreeShaLocal();

        await act.Should().ThrowAsync<AssertionException>();
    }

    [Test]
    [Description("A failed commit lookup fails the scratch chain before any write")]
    [Category("Negative")]
    public async Task CreateScratchPullRequestAsync_CommitLookupFails_Throws()
    {
        _commitGetStatus = HttpStatusCode.InternalServerError;
        var testBase = CreateTestBase();
        PointCleanupHelperAtLoopback(testBase);

        var act = async () => await testBase.CreateScratchPullRequestLocal(ScratchPullTitle);

        await act.Should().ThrowAsync<AssertionException>();
    }

    [Test]
    [Description("A failed blob create fails the scratch chain")]
    [Category("Negative")]
    public async Task CreateScratchPullRequestAsync_BlobCreateFails_Throws()
    {
        _blobPostStatus = HttpStatusCode.InternalServerError;
        var testBase = CreateTestBase();
        PointCleanupHelperAtLoopback(testBase);

        var act = async () => await testBase.CreateScratchPullRequestLocal(ScratchPullTitle);

        await act.Should().ThrowAsync<AssertionException>();
    }

    [Test]
    [Description("A failed commit create fails the scratch chain")]
    [Category("Negative")]
    public async Task CreateScratchPullRequestAsync_CommitCreateFails_Throws()
    {
        _commitPostStatus = HttpStatusCode.InternalServerError;
        var testBase = CreateTestBase();
        PointCleanupHelperAtLoopback(testBase);

        var act = async () => await testBase.CreateScratchPullRequestLocal(ScratchPullTitle);

        await act.Should().ThrowAsync<AssertionException>();
    }

    [Test]
    [Description("A failed head-ref create fails the scratch chain")]
    [Category("Negative")]
    public async Task CreateScratchPullRequestAsync_HeadRefCreateFails_Throws()
    {
        _refPostFailIndex = 1;
        var testBase = CreateTestBase();
        PointCleanupHelperAtLoopback(testBase);

        var act = async () => await testBase.CreateScratchPullRequestLocal(ScratchPullTitle);

        await act.Should().ThrowAsync<AssertionException>();
    }

    [Test]
    [Description("A failed base-ref create fails the scratch chain")]
    [Category("Negative")]
    public async Task CreateScratchPullRequestAsync_BaseRefCreateFails_Throws()
    {
        _refPostFailIndex = 2;
        var testBase = CreateTestBase();
        PointCleanupHelperAtLoopback(testBase);

        var act = async () => await testBase.CreateScratchPullRequestLocal(ScratchPullTitle);

        await act.Should().ThrowAsync<AssertionException>();
    }

    private TestableGitHubTestBase CreateTestBase()
    {
        var testBase = new TestableGitHubTestBase();
        testBase.UseLocal(new Uri($"http://127.0.0.1:{_port}/"));

        return testBase;
    }

    private void PointCleanupHelperAtLoopback(TestableGitHubTestBase testBase)
    {
        var cleanupField = typeof(GitHubTestBase).GetField("_cleanup", BindingFlags.Instance | BindingFlags.NonPublic);
        cleanupField.Should().NotBeNull("GitHubTestBase holds its cleanup helper in a private field");
        var cleanup = cleanupField!.GetValue(testBase);
        cleanup.Should().NotBeNull();
        var clientProperty = typeof(RequestHelper).GetProperty("Client", BindingFlags.Instance | BindingFlags.NonPublic);
        clientProperty.Should().NotBeNull("RequestHelper exposes its client as a protected property");
        clientProperty!.SetValue(cleanup, new RestClient(new Uri($"http://127.0.0.1:{_port}/")));
    }

    private async Task RespondLoopAsync()
    {
        while (_listener.IsListening)
        {
            HttpListenerContext context;
            try
            {
                context = await _listener.GetContextAsync();
            }
            catch (Exception)
            {
                return;
            }

            string body;
            using (var reader = new StreamReader(context.Request.InputStream, Encoding.UTF8))
            {
                body = await reader.ReadToEndAsync();
            }

            _requests.Add((context.Request.HttpMethod, context.Request.Url?.ToString() ?? string.Empty, body));
            _lastHeaders = context.Request.Headers;

            var (status, responseBody) = Route(context.Request.HttpMethod, context.Request.Url?.AbsolutePath ?? string.Empty);
            context.Response.StatusCode = (int)status;
            if (responseBody.Length > 0)
            {
                context.Response.ContentType = "application/json";
                var bytes = Encoding.UTF8.GetBytes(responseBody);
                await context.Response.OutputStream.WriteAsync(bytes);
            }

            context.Response.Close();
        }
    }

    private (HttpStatusCode Status, string Body) Route(string method, string path)
    {
        if (method == "GET")
        {
            if (path.EndsWith("/probe", StringComparison.Ordinal))
            {
                return (HttpStatusCode.OK, "{}");
            }

            if (path.Contains("/branches/", StringComparison.Ordinal))
            {
                return (_branchStatus, BranchJson);
            }

            if (path.Contains("/git/commits/", StringComparison.Ordinal))
            {
                return (_commitGetStatus, CommitJson);
            }

            if (path.EndsWith("/invitations", StringComparison.Ordinal))
            {
                return (_invitationsStatus, _invitationsJson);
            }

            if (path.EndsWith("/collaborators", StringComparison.Ordinal))
            {
                return (_collaboratorsStatus, _collaboratorsJson);
            }
        }

        if (method == "POST")
        {
            if (path.EndsWith("/git/blobs", StringComparison.Ordinal))
            {
                return (_blobPostStatus, BlobJson);
            }

            if (path.EndsWith("/git/trees", StringComparison.Ordinal))
            {
                return (HttpStatusCode.Created, TreeJson);
            }

            if (path.EndsWith("/git/commits", StringComparison.Ordinal))
            {
                return (_commitPostStatus, NewCommitJson);
            }

            if (path.EndsWith("/git/refs", StringComparison.Ordinal))
            {
                _refPostCount++;
                if (_refPostCount == _refPostFailIndex)
                {
                    return (HttpStatusCode.InternalServerError, NotFoundJson);
                }

                return (HttpStatusCode.Created, RefJson);
            }

            if (path.EndsWith("/pulls", StringComparison.Ordinal))
            {
                return (_pullCreateStatus, _pullCreateBody);
            }
        }

        if (method == "PATCH")
        {
            if (path.Contains("/pulls/", StringComparison.Ordinal))
            {
                return (HttpStatusCode.OK, PullJson);
            }

            if (path.Contains("/issues/", StringComparison.Ordinal))
            {
                return (HttpStatusCode.OK, IssueJson);
            }
        }

        if (method == "DELETE")
        {
            if (path.Contains("/git/refs/", StringComparison.Ordinal) ||
                path.Contains("/invitations/", StringComparison.Ordinal))
            {
                return (HttpStatusCode.NoContent, string.Empty);
            }

            if (path.Contains("/collaborators/", StringComparison.Ordinal))
            {
                return (_collaboratorDeleteStatus, string.Empty);
            }
        }

        return (HttpStatusCode.NotFound, NotFoundJson);
    }

    private static int GetFreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();

        return port;
    }
}
