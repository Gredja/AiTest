using Core.Models.GitHub;
using Core.Config;
using Core.Helpers;
using Core.Helpers.GitHub;
using System.Net;
using FluentAssertions;
using static Core.Helpers.GitHub.GitHubParamHelper;
using static Core.Helpers.TestDataConstants;

namespace Api.GitHub.Branches;

[TestFixture]
[AllureNUnit]
[Category("GitHub")]
public class GetBranchesTests : GitHubTestBase
{
    [Test]
    [Category("HealthCheck")]
    [Description("10.1 GET /repos/{owner}/{repo}/branches returns 200 OK")]
    public async Task GetBranches_ReturnsOk()
    {
        var response = await Get<List<BranchModelResponse>>(GitHubEndpoints.RepoBranches,
            TestRepoParam());

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
    }

    [Test]
    [Category("ContractCheck")]
    [Description("10.2 Response matches expected contract")]
    public async Task GetBranches_ResponseMatchesContract()
    {
        var response = await Get<List<BranchModelResponse>>(GitHubEndpoints.RepoBranches,
            TestRepoParam());

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data.Should().NotBeEmpty();
        response.Data!.First().ShouldHaveValidContract();
    }

    [Test]
    [Category("Regression")]
    [Description("10.3 Each branch has valid fields")]
    public async Task GetBranches_HasValidFields()
    {
        var response = await Get<List<BranchModelResponse>>(GitHubEndpoints.RepoBranches,
            TestRepoParam());

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.ForEach(branch => branch.ShouldHaveValidFields());
    }

    [Test]
    [Category("Smoke")]
    [Description("10.4 Content-Type is application/json")]
    public async Task GetBranches_ContentTypeIsJson()
    {
        var response = await Get<List<BranchModelResponse>>(GitHubEndpoints.RepoBranches,
            TestRepoParam());

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.ContentType.Should().Contain(AssertHelper.JsonContentType);
    }

    [Test]
    [Category("Smoke")]
    [Description("10.5 Pagination works with per_page param")]
    public async Task GetBranches_PaginationWorks()
    {
        var response = await Get<List<BranchModelResponse>>(GitHubEndpoints.RepoBranches,
            [.. TestRepoParam(), .. PaginationParams(FirstPage, SmallPageSize)]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Count.Should().BeLessThanOrEqualTo(SmallPageSize);
    }

    [Test]
    [Category("Performance")]
    [Description("10.6 Response time < 5 seconds")]
    public async Task GetBranches_ResponseTimeIsAcceptable()
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var response = await Get<List<BranchModelResponse>>(GitHubEndpoints.RepoBranches,
            TestRepoParam());
        stopwatch.Stop();

        AssertHelper.ShouldBeWithinResponseBudget(stopwatch.ElapsedMilliseconds);
    }

    [Test]
    [Category("Smoke")]
    [Description("10.7 Pagination with per_page=1 returns at most 1 branch")]
    public async Task GetBranches_PaginationPerOne()
    {
        var response = await Get<List<BranchModelResponse>>(GitHubEndpoints.RepoBranches,
            [.. TestRepoParam(), .. PaginationParams(FirstPage, SingleItemPageSize)]);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Count.Should().BeLessThanOrEqualTo(SingleItemPageSize);
    }

    [Test]
    [Category("Regression")]
    [Description("10.8 All branch names are unique")]
    public async Task GetBranches_AllNamesAreUnique()
    {
        var response = await Get<List<BranchModelResponse>>(GitHubEndpoints.RepoBranches,
            TestRepoParam());

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        var names = response.Data!.Select(branch => branch.Name);
        names.Should().OnlyHaveUniqueItems();
    }

    [Test]
    [Category("Regression")]
    [Description("10.9 Each branch commit SHA is 40 hex chars")]
    public async Task GetBranches_EachCommitShaIsValid()
    {
        var response = await Get<List<BranchModelResponse>>(GitHubEndpoints.RepoBranches,
            TestRepoParam());

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data.Should().OnlyContain(branch =>
            branch.Commit.Sha.IsGitSha());
    }

    [Test]
    [Category("Negative")]
    [Description("10.10 Non-existent repo returns 404")]
    public async Task GetBranches_NonExistentRepo_ReturnsNotFound()
    {
        var response = await Get<List<BranchModelResponse>>(GitHubEndpoints.RepoBranches,
            RepoParam(GitHubEndpoints.NonExistentUser, GitHubEndpoints.NonExistentRepoName));

        response.ShouldHaveError(HttpStatusCode.NotFound, GitHubErrors.NotFound);
    }

    [Test]
    [Category("Negative")]
    [Description("10.11 Non-existent branch returns 404")]
    public async Task GetBranches_NonExistentBranch_ReturnsNotFound()
    {
        var response = await Get<List<BranchModelResponse>>(GitHubEndpoints.RepoBranchByName,
            [.. TestRepoParam(), .. BranchNameParam(GitHubEndpoints.NonExistentBranchName)]);

        response.ShouldHaveError(HttpStatusCode.NotFound, GitHubErrors.BranchNotFound);
    }

    [Test]
    [Category("Negative")]
    [Description("10.12 Invalid token returns 401")]
    public async Task GetBranches_InvalidToken_ReturnsUnauthorized()
    {
        var response = await ExecuteWithAuthorization(
            GitHubEndpoints.RepoBranches, InvalidAuthorization, TestRepoParam());

        response.ShouldHaveError(HttpStatusCode.Unauthorized, GitHubErrors.BadCredentials);
    }

    [Test]
    [Category("Negative")]
    [Description("10.13 Non-existent owner returns 404")]
    public async Task GetBranches_NonExistentOwner_ReturnsNotFound()
    {
        var response = await Get<List<BranchModelResponse>>(GitHubEndpoints.RepoBranches,
            RepoParam(GitHubEndpoints.NonExistentUser, ParseRepo().Repo));

        response.ShouldHaveError(HttpStatusCode.NotFound, GitHubErrors.NotFound);
    }
}
