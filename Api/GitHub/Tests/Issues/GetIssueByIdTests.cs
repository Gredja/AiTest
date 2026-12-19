using Core.Models.GitHub;
using Core.Config;
using Core.Generators.GitHub;
using Core.Helpers;
using Core.Helpers.GitHub;
using System.Net;
using FluentAssertions;
using static Core.Helpers.GitHub.GitHubParamHelper;
using static Core.Helpers.TestDataConstants;

namespace Api.GitHub.Issues;

[TestFixture]
[AllureNUnit]
[Category("GitHub")]
public class GetIssueByIdTests : GitHubTestBase
{
    private int? _createdIssueNumber;
    private int _issueNumber;

    [OneTimeSetUp]
    public async Task OneTimeSetup()
    {
        var issues = await Get<List<IssueModelResponse>>(GitHubEndpoints.RepoIssues,
            [.. TestRepoParam(), .. StateParam(GitHubEndpoints.StateAll)]);
        issues.ShouldHaveStatusCode(HttpStatusCode.OK);

        if (issues.Data is { Count: > 0 })
        {
            _issueNumber = issues.Data[0].Number;
            return;
        }

        // pristine sandbox: the by-id target must exist before any test runs
        // (Rules/test-practices → Guarantee Data) — the created number IS the target
        var create = await Post<CreateIssueModelRequest, IssueModelResponse>(
            GitHubEndpoints.RepoIssues,
            IssueGenerator.CreateWithTitle(IssueContractCheckTitle),
            TestRepoParam());
        create.ShouldHaveStatusCode(HttpStatusCode.Created);
        _createdIssueNumber = create.Data!.Number;
        _issueNumber = _createdIssueNumber.Value;
    }

    [Test]
    [Category("HealthCheck")]
    [Description("7.1 GET /repos/{owner}/{repo}/issues/{number} returns 200 OK")]
    public async Task GetIssueById_ReturnsOk()
    {
        var response = await Get<IssueModelResponse>(GitHubEndpoints.RepoIssueById,
            [.. TestRepoParam(), .. IssueNumberParam(_issueNumber)]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
    }

    [Test]
    [Category("ContractCheck")]
    [Description("7.2 Response matches expected contract")]
    public async Task GetIssueById_ResponseMatchesContract()
    {
        var response = await Get<IssueModelResponse>(GitHubEndpoints.RepoIssueById,
            [.. TestRepoParam(), .. IssueNumberParam(_issueNumber)]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data.Should().NotBeNull();
        response.Data!.ShouldHaveValidContract();
    }

    [Test]
    [Category("Regression")]
    [Description("7.3 Response has valid issue fields")]
    public async Task GetIssueById_HasValidFields()
    {
        var response = await Get<IssueModelResponse>(GitHubEndpoints.RepoIssueById,
            [.. TestRepoParam(), .. IssueNumberParam(_issueNumber)]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.ShouldHaveValidFields();
    }

    [Test]
    [Category("Negative")]
    [Description("7.4 Non-existent issue returns 404")]
    public async Task GetIssueById_NonExistentIssue_ReturnsNotFound()
    {
        var issues = await Get<List<IssueModelResponse>>(GitHubEndpoints.RepoIssues,
            [.. TestRepoParam(), .. StateParam(GitHubEndpoints.StateAll)]);
        issues.ShouldHaveStatusCode(HttpStatusCode.OK);
        issues.Data.Should().NotBeEmpty(IssueListNotEmptyMessage);
        var maxIssueNumber = issues.Data!.Max(issue => issue.Number);
        var nonExistentIssueNumber = maxIssueNumber + GitHubEndpoints.NonExistentIdOffset;

        var response = await Get<IssueModelResponse>(GitHubEndpoints.RepoIssueById,
            [.. TestRepoParam(), .. IssueNumberParam(nonExistentIssueNumber)]);

        response.ShouldHaveError(HttpStatusCode.NotFound, GitHubErrors.NotFound);
    }

    [Test]
    [Category("Negative")]
    [Description("7.5 Issue number 0 returns 404")]
    public async Task GetIssueById_ZeroIssueNumber_ReturnsNotFound()
    {
        var response = await Get<IssueModelResponse>(GitHubEndpoints.RepoIssueById,
            [.. TestRepoParam(), .. IssueNumberParam(0)]);

        response.ShouldHaveError(HttpStatusCode.NotFound, GitHubErrors.NotFound);
    }

    [Test]
    [Category("Negative")]
    [Description("7.6 Negative issue number returns 404")]
    public async Task GetIssueById_NegativeIssueNumber_ReturnsNotFound()
    {
        var response = await Get<IssueModelResponse>(GitHubEndpoints.RepoIssueById,
            [.. TestRepoParam(), .. IssueNumberParam(-1)]);

        response.ShouldHaveError(HttpStatusCode.NotFound, GitHubErrors.NotFound);
    }

    [Test]
    [Category("Regression")]
    [Description("7.7 Title matches expected issue")]
    public async Task GetIssueById_TitleIsNotEmpty()
    {
        var response = await Get<IssueModelResponse>(GitHubEndpoints.RepoIssueById,
            [.. TestRepoParam(), .. IssueNumberParam(_issueNumber)]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Title.Should().NotBeNullOrWhiteSpace();
    }

    [Test]
    [Category("Regression")]
    [Description("7.8 Repeated calls return same data")]
    public async Task GetIssueById_RepeatedCalls_ReturnSameData()
    {
        var firstResponse = await Get<IssueModelResponse>(GitHubEndpoints.RepoIssueById,
            [.. TestRepoParam(), .. IssueNumberParam(_issueNumber)]);
        var secondResponse = await Get<IssueModelResponse>(GitHubEndpoints.RepoIssueById,
            [.. TestRepoParam(), .. IssueNumberParam(_issueNumber)]);

        firstResponse.ShouldHaveStatusCode(HttpStatusCode.OK);
        secondResponse.ShouldHaveStatusCode(HttpStatusCode.OK);
        firstResponse.Data!.Id.Should().Be(secondResponse.Data!.Id);
        firstResponse.Data!.Title.Should().Be(secondResponse.Data!.Title);
    }

    [Test]
    [Category("Negative")]
    [Description("7.9 Non-numeric issue number returns 404")]
    public async Task GetIssueById_InvalidSegment_ReturnsNotFound()
    {
        var response = await Get<IssueModelResponse>(GitHubEndpoints.RepoIssueById,
            [.. TestRepoParam(), .. IssueNumberParam(NonNumericValue)]);

        response.ShouldHaveError(HttpStatusCode.NotFound, GitHubErrors.NotFound);
    }

    [Test]
    [Category("Negative")]
    [Description("7.10 Issue number int.MaxValue returns 404")]
    public async Task GetIssueById_IntMaxIssueNumber_ReturnsNotFound()
    {
        var response = await Get<IssueModelResponse>(GitHubEndpoints.RepoIssueById,
            [.. TestRepoParam(), .. IssueNumberParam(int.MaxValue)]);

        response.ShouldHaveError(HttpStatusCode.NotFound, GitHubErrors.NotFound);
    }

    [Test]
    [Category("Smoke")]
    [Description("7.11 Content-Type is application/json")]
    public async Task GetIssueById_ContentTypeIsJson()
    {
        var response = await Get<IssueModelResponse>(GitHubEndpoints.RepoIssueById,
            [.. TestRepoParam(), .. IssueNumberParam(_issueNumber)]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.ContentType.Should().Contain(AssertHelper.JsonContentType);
    }

    [Test]
    [Category("Performance")]
    [Description("7.12 Response time < 5 seconds")]
    public async Task GetIssueById_ResponseTimeIsAcceptable()
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var response = await Get<IssueModelResponse>(GitHubEndpoints.RepoIssueById,
            [.. TestRepoParam(), .. IssueNumberParam(_issueNumber)]);
        stopwatch.Stop();

        AssertHelper.ShouldBeWithinResponseBudget(stopwatch.ElapsedMilliseconds);
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown() => await CleanupIssueAsync(_createdIssueNumber);
}
