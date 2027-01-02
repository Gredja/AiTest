using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Core.Config;
using Core.Helpers.GitHub;
using FluentAssertions;
using RestSharp;
using RestSharp.Interceptors;

namespace Api.CoreHelpers;

[TestFixture]
[AllureNUnit]
[Category("Core")]
public class GitHubCleanupHelperTests
{
    private const long CommentId = 555;
    private const int IssueNumber = 42;
    private const long InvitationId = 9;
    private const long ReleaseId = 88;
    private const int PullNumber = 7;
    private const string HeadRefBranch = "scratch-head";
    private const string BaseRefBranch = "scratch-base";

    private static readonly string PullJson = JsonSerializer.Serialize(
        new { number = PullNumber, state = "closed", title = "scratch pull" });
    private static readonly string IssueJson = JsonSerializer.Serialize(
        new { number = IssueNumber, state = "closed", title = "scratch issue" });
    private const string NotFoundJson = """{"message":"Not Found"}""";

    private HttpListener _listener;
    private int _port;
    private readonly List<(string Method, string Url)> _requests = [];
    private HttpStatusCode _commentDeleteStatus = HttpStatusCode.NoContent;

    private sealed class TestableCleanupHelper : GitHubCleanupHelper
    {
        public void UseLocal(Uri baseUri) => Client = new RestClient(baseUri);

        public void UseThrowingClient(Exception exception) =>
            Client = new RestClient(new RestClientOptions(new Uri("http://127.0.0.1:1/"))
            {
                Interceptors = [new ThrowingInterceptor(exception)]
            });
    }

    private sealed class ThrowingInterceptor(Exception exception) : Interceptor
    {
        public override ValueTask BeforeRequest(RestRequest request, CancellationToken cancellationToken) =>
            throw exception;
    }

    [SetUp]
    public void StartListener()
    {
        _port = GetFreePort();
        _requests.Clear();
        _commentDeleteStatus = HttpStatusCode.NoContent;
        _listener = new HttpListener();
        _listener.Prefixes.Add($"http://127.0.0.1:{_port}/");
        _listener.Start();
        _ = RespondLoopAsync();
    }

    [TearDown]
    public void StopListener() => _listener.Close();

    [Test]
    [Description("Cleanup without an id makes no request")]
    [Category("Regression")]
    public async Task Cleanup_NullIds_MakeNoRequest()
    {
        var helper = CreateHelper();

        await helper.CleanupCommentAsync(null);
        await helper.CleanupIssueAsync(null);
        await helper.CleanupInvitationAsync(null);
        await helper.CleanupReleaseAsync(null);

        _requests.Should().BeEmpty();
    }

    [Test]
    [Description("Comment cleanup deletes the seeded comment by id")]
    [Category("Regression")]
    public async Task CleanupCommentAsync_WithId_DeletesComment()
    {
        var helper = CreateHelper();

        await helper.CleanupCommentAsync(CommentId);

        var request = _requests.Should().ContainSingle().Subject;
        request.Method.Should().Be("DELETE");
        Uri.UnescapeDataString(request.Url).Should().EndWith(
            $"/repos/{TestConfig.GitHubTestRepo}/issues/comments/{CommentId}");
    }

    [Test]
    [Description("Issue cleanup closes the seeded issue instead of deleting it")]
    [Category("Regression")]
    public async Task CleanupIssueAsync_WithNumber_ClosesIssue()
    {
        var helper = CreateHelper();

        await helper.CleanupIssueAsync(IssueNumber);

        var request = _requests.Should().ContainSingle().Subject;
        request.Method.Should().Be("PATCH");
        Uri.UnescapeDataString(request.Url).Should().EndWith(
            $"/repos/{TestConfig.GitHubTestRepo}/issues/{IssueNumber}");
    }

    [Test]
    [Description("Invitation cleanup revokes the seeded invitation by id")]
    [Category("Regression")]
    public async Task CleanupInvitationAsync_WithId_DeletesInvitation()
    {
        var helper = CreateHelper();

        await helper.CleanupInvitationAsync(InvitationId);

        var request = _requests.Should().ContainSingle().Subject;
        request.Method.Should().Be("DELETE");
        Uri.UnescapeDataString(request.Url).Should().EndWith(
            $"/repos/{TestConfig.GitHubTestRepo}/invitations/{InvitationId}");
    }

    [Test]
    [Description("Release cleanup deletes the seeded release by id")]
    [Category("Regression")]
    public async Task CleanupReleaseAsync_WithId_DeletesRelease()
    {
        var helper = CreateHelper();

        await helper.CleanupReleaseAsync(ReleaseId);

        var request = _requests.Should().ContainSingle().Subject;
        request.Method.Should().Be("DELETE");
        Uri.UnescapeDataString(request.Url).Should().EndWith(
            $"/repos/{TestConfig.GitHubTestRepo}/releases/{ReleaseId}");
    }

    [Test]
    [Description("A heads/ ref path reaches the endpoint unchanged")]
    [Category("Regression")]
    public async Task CleanupGitRefAsync_HeadForm_DeletesRefUnchanged()
    {
        var helper = CreateHelper();

        await helper.CleanupGitRefAsync($"heads/{HeadRefBranch}");

        var request = _requests.Should().ContainSingle().Subject;
        request.Method.Should().Be("DELETE");
        Uri.UnescapeDataString(request.Url).Should().EndWith(
            $"/repos/{TestConfig.GitHubTestRepo}/git/refs/heads/{HeadRefBranch}");
    }

    [Test]
    [Description("A tags/ ref path reaches the endpoint unchanged")]
    [Category("Regression")]
    public async Task CleanupGitRefAsync_TagForm_DeletesRefUnchanged()
    {
        var helper = CreateHelper();

        await helper.CleanupGitRefAsync("tags/v1");

        var request = _requests.Should().ContainSingle().Subject;
        request.Method.Should().Be("DELETE");
        Uri.UnescapeDataString(request.Url).Should().EndWith(
            $"/repos/{TestConfig.GitHubTestRepo}/git/refs/tags/v1");
    }

    [Test]
    [Description("A refs/heads/ ref path is normalized to heads/")]
    [Category("Regression")]
    public async Task CleanupGitRefAsync_FullRefsHeadsForm_NormalizesToHeads()
    {
        var helper = CreateHelper();

        await helper.CleanupGitRefAsync($"refs/heads/{HeadRefBranch}");

        var request = _requests.Should().ContainSingle().Subject;
        request.Method.Should().Be("DELETE");
        Uri.UnescapeDataString(request.Url).Should().EndWith(
            $"/repos/{TestConfig.GitHubTestRepo}/git/refs/heads/{HeadRefBranch}");
    }

    [Test]
    [Description("A refs/tags/ ref path is normalized to tags/")]
    [Category("Regression")]
    public async Task CleanupGitRefAsync_FullRefsTagsForm_NormalizesToTags()
    {
        var helper = CreateHelper();

        await helper.CleanupGitRefAsync("refs/tags/v1");

        var request = _requests.Should().ContainSingle().Subject;
        request.Method.Should().Be("DELETE");
        Uri.UnescapeDataString(request.Url).Should().EndWith(
            $"/repos/{TestConfig.GitHubTestRepo}/git/refs/tags/v1");
    }

    [Test]
    [Description("A bare ref name is prefixed with heads/")]
    [Category("Regression")]
    public async Task CleanupGitRefAsync_BareName_PrefixedWithHeads()
    {
        var helper = CreateHelper();

        await helper.CleanupGitRefAsync(HeadRefBranch);

        var request = _requests.Should().ContainSingle().Subject;
        request.Method.Should().Be("DELETE");
        Uri.UnescapeDataString(request.Url).Should().EndWith(
            $"/repos/{TestConfig.GitHubTestRepo}/git/refs/heads/{HeadRefBranch}");
    }

    [Test]
    [Description("Pull cleanup closes the pull request and deletes both branches")]
    [Category("Regression")]
    public async Task CleanupPullRequestAsync_WithPullNumber_ClosesPullAndDeletesBranches()
    {
        var helper = CreateHelper();

        await helper.CleanupPullRequestAsync(PullNumber, HeadRefBranch, BaseRefBranch);

        _requests.Should().HaveCount(3);
        _requests[0].Method.Should().Be("PATCH");
        Uri.UnescapeDataString(_requests[0].Url).Should().EndWith(
            $"/repos/{TestConfig.GitHubTestRepo}/pulls/{PullNumber}");
        var branchDeletes = _requests.Skip(1).ToList();
        branchDeletes.Should().OnlyContain(request => request.Method == "DELETE");
        Uri.UnescapeDataString(branchDeletes[0].Url).Should().EndWith(
            $"/repos/{TestConfig.GitHubTestRepo}/git/refs/heads/{HeadRefBranch}");
        Uri.UnescapeDataString(branchDeletes[1].Url).Should().EndWith(
            $"/repos/{TestConfig.GitHubTestRepo}/git/refs/heads/{BaseRefBranch}");
    }

    [Test]
    [Description("Pull cleanup without a number skips the close but still deletes both branches")]
    [Category("Negative")]
    public async Task CleanupPullRequestAsync_NullPullNumber_SkipsClose()
    {
        var helper = CreateHelper();

        await helper.CleanupPullRequestAsync(null, HeadRefBranch, BaseRefBranch);

        _requests.Should().HaveCount(2);
        _requests.Should().OnlyContain(request => request.Method == "DELETE");
    }

    [Test]
    [Description("A server error during cleanup warns instead of failing the run")]
    [Category("Negative")]
    public async Task CleanupCommentAsync_ServerError_DoesNotThrow()
    {
        _commentDeleteStatus = HttpStatusCode.InternalServerError;
        var helper = CreateHelper();

        var act = async () => await helper.CleanupCommentAsync(CommentId);

        await act.Should().NotThrowAsync();
        _requests.Should().ContainSingle();
    }

    [Test]
    [Description("A not-found during cleanup is tolerated without throwing")]
    [Category("Negative")]
    public async Task CleanupCommentAsync_NotFound_DoesNotThrow()
    {
        _commentDeleteStatus = HttpStatusCode.NotFound;
        var helper = CreateHelper();

        var act = async () => await helper.CleanupCommentAsync(CommentId);

        await act.Should().NotThrowAsync();
        _requests.Should().ContainSingle();
    }

    [Test]
    [Description("An HttpRequestException during cleanup warns instead of failing the run")]
    [Category("Negative")]
    public async Task CleanupCommentAsync_HttpRequestException_DoesNotThrow()
    {
        var helper = new TestableCleanupHelper();
        helper.UseThrowingClient(new HttpRequestException("connection failed"));

        var act = async () => await helper.CleanupCommentAsync(CommentId);

        await act.Should().NotThrowAsync();
        _requests.Should().BeEmpty();
    }

    [Test]
    [Description("An OperationCanceledException during cleanup warns instead of failing the run")]
    [Category("Negative")]
    public async Task CleanupCommentAsync_OperationCanceled_DoesNotThrow()
    {
        var helper = new TestableCleanupHelper();
        helper.UseThrowingClient(new OperationCanceledException("cleanup cancelled"));

        var act = async () => await helper.CleanupCommentAsync(CommentId);

        await act.Should().NotThrowAsync();
        _requests.Should().BeEmpty();
    }

    private TestableCleanupHelper CreateHelper()
    {
        var helper = new TestableCleanupHelper();
        helper.UseLocal(new Uri($"http://127.0.0.1:{_port}/"));

        return helper;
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

            _requests.Add((context.Request.HttpMethod, context.Request.Url?.ToString() ?? string.Empty));
            using (var reader = new StreamReader(context.Request.InputStream, Encoding.UTF8))
            {
                _ = await reader.ReadToEndAsync();
            }

            var (status, body) = Route(context.Request.HttpMethod, context.Request.Url?.AbsolutePath ?? string.Empty);
            context.Response.StatusCode = (int)status;
            if (body.Length > 0)
            {
                context.Response.ContentType = "application/json";
                var bytes = Encoding.UTF8.GetBytes(body);
                await context.Response.OutputStream.WriteAsync(bytes);
            }

            context.Response.Close();
        }
    }

    private (HttpStatusCode Status, string Body) Route(string method, string path)
    {
        if (method == "DELETE")
        {
            if (path.Contains("/issues/comments/", StringComparison.Ordinal))
            {
                return (_commentDeleteStatus, string.Empty);
            }

            if (path.Contains("/git/refs/", StringComparison.Ordinal) ||
                path.Contains("/invitations/", StringComparison.Ordinal) ||
                path.Contains("/releases/", StringComparison.Ordinal))
            {
                return (HttpStatusCode.NoContent, string.Empty);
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
