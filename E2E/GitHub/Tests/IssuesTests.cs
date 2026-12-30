using Core.Config;
using Core.Generators.GitHub;
using Core.Helpers;
using Core.Models.GitHub;
using System.Net;
using RestSharp;
using FluentAssertions;
using static Core.Helpers.GitHub.GitHubParamHelper;
using static Core.Helpers.TestDataConstants;
using E2E.GitHub.Tests.Support;

namespace E2E.GitHub.Tests;

[TestFixture]
[AllureNUnit]
[Category("GitHubE2E")]
public class IssuesTests : GitHubE2ETestBase
{
    private readonly List<int> _createdIssueNumbers = [];

    private readonly List<string> _issueLabels = [BugLabel, UrgentLabel];

    private const string SpecialCharsTitle = "E2E special <title> & \"quoted\" — Ünïcödé #42";

    private const string SpecialCharsBody =
        "Markdown *body* with <b>html</b>, emoji \U0001F600, pipe | and newline\nsecond line";

    [Test]
    [Category("Regression")]
    [Description("E2E-10.1 Full-field issue create → 201 → content matches request → GET read-back → close in teardown")]
    public async Task Issues_CreateAllFields_ReadBackMatches()
    {
        var request = IssueGenerator.WithTitleBodyLabels("E2E full-field", "E2E full-field body", _issueLabels);
        var created = await CreateIssueTrackedAsync(request, _createdIssueNumbers);
        created.ShouldHaveValidFields();

        // Labels: request List<string> vs response List<Label> — ShouldMatchRequest cannot compare across these shapes (documented exception, Rules/assertions.md)
        created.Title.Should().Be(request.Title);
        created.Body.Should().Be(request.Body);
        created.Labels.Select(label => label.Name).Should().BeEquivalentTo(request.Labels);
        created.State.Should().Be(GitHubEndpoints.StateOpen);

        var readBack = await Get<IssueModelResponse>(GitHubEndpoints.RepoIssueById, IssueParams(created.Number));
        readBack.ShouldHaveStatusCode(HttpStatusCode.OK);
        readBack.Data!.Number.Should().Be(created.Number);
        readBack.Data.Title.Should().Be(request.Title);
        readBack.Data.Body.Should().Be(request.Body);
        readBack.Data.State.Should().Be(GitHubEndpoints.StateOpen);
        readBack.Data.Labels.Select(label => label.Name).Should().BeEquivalentTo(request.Labels);
    }

    [Test]
    [Category("Regression")]
    [Description("E2E-10.2 PATCH title+body+labels in one call → changed fields persist, state preserved → read-back")]
    public async Task Issues_PatchTitleBodyLabels_ChangedFieldsPersist()
    {
        var created = await CreateIssueTrackedAsync(
            IssueGenerator.CreateRandom("E2E patch source", "E2E patch source body"),
            _createdIssueNumbers);

        var patchRequest = IssueGenerator.WithTitleBodyLabels("E2E patch target", "E2E patch target body", _issueLabels);

        var patched = await Patch<CreateIssueModelRequest, IssueModelResponse>(
            GitHubEndpoints.RepoIssueById, patchRequest, IssueParams(created.Number));
        patched.ShouldHaveStatusCode(HttpStatusCode.OK);
        patched.Data!.Title.Should().Be(patchRequest.Title);
        patched.Data.Body.Should().Be(patchRequest.Body);
        patched.Data.State.Should().Be(GitHubEndpoints.StateOpen, "content PATCH must not touch state (OB §19)");
        patched.Data.Labels.Select(label => label.Name).Should().BeEquivalentTo(patchRequest.Labels);

        var readBack = await Get<IssueModelResponse>(GitHubEndpoints.RepoIssueById, IssueParams(created.Number));
        readBack.ShouldHaveStatusCode(HttpStatusCode.OK);
        readBack.Data!.Title.Should().Be(patchRequest.Title);
        readBack.Data.Body.Should().Be(patchRequest.Body);
        readBack.Data.State.Should().Be(GitHubEndpoints.StateOpen);
        readBack.Data.Labels.Select(label => label.Name).Should().BeEquivalentTo(patchRequest.Labels);
    }

    [Test]
    [Category("Regression")]
    [Description("E2E-10.3 Close one of two issues → own open-count decrements, sibling unaffected")]
    public async Task Issues_CloseOneOfTwo_OpenListCountDecrements()
    {
        var first = await CreateIssueTrackedAsync(
            IssueGenerator.CreateRandom("E2E count first"), _createdIssueNumbers);
        var second = await CreateIssueTrackedAsync(
            IssueGenerator.CreateRandom("E2E count second"), _createdIssueNumbers);

        await WaitUntilIssueInStateListAsync(first.Number, GitHubEndpoints.StateOpen, isPresent: true);
        await WaitUntilIssueInStateListAsync(second.Number, GitHubEndpoints.StateOpen, isPresent: true);

        var openBefore = await Get<List<IssueModelResponse>>(GitHubEndpoints.RepoIssues,
            [.. TestRepoParam(), .. StateParam(GitHubEndpoints.StateOpen)]);
        openBefore.ShouldHaveStatusCode(HttpStatusCode.OK);

        await PatchIssueStateAsync(first.Number, GitHubEndpoints.StateClosed);
        await WaitUntilIssueInStateListAsync(first.Number, GitHubEndpoints.StateOpen, isPresent: false);

        var openAfter = await Get<List<IssueModelResponse>>(GitHubEndpoints.RepoIssues,
            [.. TestRepoParam(), .. StateParam(GitHubEndpoints.StateOpen)]);
        openAfter.ShouldHaveStatusCode(HttpStatusCode.OK);

        // count only this test's issues — foreign closes between the two GETs must not affect the invariant
        var ownNumbers = new[] { first.Number, second.Number };
        var ownBefore = openBefore.Data!.Count(issue => ownNumbers.Contains(issue.Number));
        var ownAfter = openAfter.Data!.Count(issue => ownNumbers.Contains(issue.Number));
        ownBefore.Should().Be(2, "both created issues must be visible in the open list before the close");
        ownAfter.Should().Be(ownBefore - 1,
            "closing one of two own issues must decrement their open count by exactly one");
        openAfter.Data.Should().Contain(issue => issue.Number == second.Number,
            "the sibling issue must remain in the open list");

        await AssertIssueStateAsync(second.Number, GitHubEndpoints.StateOpen,
            "the sibling issue must stay open");
    }

    [Test]
    [Category("Negative")]
    [Description("E2E-10.4 DELETE issue → 404 (endpoint absent, OB §24) → fallback PATCH close succeeds")]
    public async Task Issues_DeleteEndpointAbsent_FallbackCloseCleans()
    {
        var created = await CreateIssueTrackedAsync(
            IssueGenerator.CreateRandom("E2E delete-absent"), _createdIssueNumbers);

        var deleteResponse = await Delete<object>(GitHubEndpoints.RepoIssueById, IssueParams(created.Number));
        deleteResponse.ShouldHaveError(HttpStatusCode.NotFound, GitHubErrors.NotFound);

        await PatchIssueStateAsync(created.Number, GitHubEndpoints.StateClosed);
        await AssertIssueStateAsync(created.Number, GitHubEndpoints.StateClosed,
            "cleanup must fall back to close — DELETE /issues/{n} is absent (OB §24)");
    }

    [Test]
    [Category("Regression")]
    [Description("E2E-10.5 Rapid create→close→create cycle → both issues persist with correct states")]
    public async Task Issues_RapidCreateCloseCreate_BothPersisted()
    {
        var first = await CreateIssueTrackedAsync(
            IssueGenerator.CreateRandom("E2E rapid first"), _createdIssueNumbers);
        await PatchIssueStateAsync(first.Number, GitHubEndpoints.StateClosed);
        await AssertIssueStateAsync(first.Number, GitHubEndpoints.StateClosed,
            "the first issue must close before the second create");

        var second = await CreateIssueTrackedAsync(
            IssueGenerator.CreateRandom("E2E rapid second"), _createdIssueNumbers);
        await AssertIssueStateAsync(second.Number, GitHubEndpoints.StateOpen,
            "the second issue must open while the first stays closed");
        await AssertIssueStateAsync(first.Number, GitHubEndpoints.StateClosed,
            "the first issue must stay closed after the second create");
    }

    [Test]
    [Category("Regression")]
    [Description("E2E-10.6 Special-char title/body → 201 → GET read-back fidelity → close in teardown")]
    public async Task Issues_CreateSpecialChars_ReadBackMatches()
    {
        var request = IssueGenerator.CreateWithTitle(SpecialCharsTitle);
        request.Body = SpecialCharsBody;

        var created = await CreateIssueTrackedAsync(request, _createdIssueNumbers);
        created.Title.Should().Be(SpecialCharsTitle);
        created.Body.Should().Be(SpecialCharsBody);

        var readBack = await Get<IssueModelResponse>(GitHubEndpoints.RepoIssueById, IssueParams(created.Number));
        readBack.ShouldHaveStatusCode(HttpStatusCode.OK);
        readBack.Data!.Title.Should().Be(SpecialCharsTitle);
        readBack.Data.Body.Should().Be(SpecialCharsBody);
        readBack.Data.State.Should().Be(GitHubEndpoints.StateOpen);
    }

    [Test]
    [Category("Smoke")]
    [Description("E2E-10.7 Title-only create (optionals omitted) → 201, state=\"open\", id>0 → close in teardown")]
    public async Task Issues_CreateTitleOnly_ReturnsCreatedOpen()
    {
        var created = await CreateIssueTrackedAsync(
            IssueGenerator.CreateRandom("E2E title-only"), _createdIssueNumbers);

        created.ShouldHaveValidFields();
        created.State.Should().Be(GitHubEndpoints.StateOpen);
    }

    [Test]
    [Category("Negative")]
    [Description("E2E-10.8 POST without Authorization → 401, message \"Requires authentication\" (OB §17)")]
    public async Task Issues_CreateWithoutAuth_Returns401()
    {
        var request = new RestRequest(GitHubEndpoints.RepoIssues, Method.Post)
        {
            RequestFormat = DataFormat.Json
        };
        request.AddJsonBody(IssueGenerator.CreateRandom("E2E no-auth"));
        AddParams(request, TestRepoParam());

        var response = await Client.ExecuteAsync(request);

        response.ShouldHaveError(HttpStatusCode.Unauthorized, GitHubErrors.RequiresAuthentication);
    }

    [Test]
    [Category("Negative")]
    [Description("E2E-10.9 POST without title → 422, message names the offending field (OB §17)")]
    public async Task Issues_MissingTitle_Returns422()
    {
        var body = new Dictionary<string, object> { [JsonFields.Body] = "Body without title" };

        var response = await Post<Dictionary<string, object>, IssueModelResponse>(
            GitHubEndpoints.RepoIssues, body, TestRepoParam());

        response.ShouldHaveError(HttpStatusCode.UnprocessableEntity, GitHubErrors.MissingTitle);
    }

    [Test]
    [Category("Negative")]
    [Description("E2E-10.10 POST labels:null → 422 \"nil is not an array\" (OB §17)")]
    public async Task Issues_CreateLabelsNull_Returns422()
    {
        var body = new Dictionary<string, object?>
        {
            [JsonFields.Title] = ProbeTitle,
            [JsonFields.Labels] = null
        };

        var response = await Post<Dictionary<string, object?>, IssueModelResponse>(
            GitHubEndpoints.RepoIssues, body, TestRepoParam());

        response.ShouldHaveError(HttpStatusCode.UnprocessableEntity, GitHubErrors.LabelsNull);
    }

    [Test]
    [Category("Negative")]
    [Description("E2E-10.11 POST to non-existent repo → 404 \"Not Found\" (OB §17)")]
    public async Task Issues_CreateNonExistentRepo_Returns404()
    {
        var (owner, _) = ParseRepo();

        var response = await Post<CreateIssueModelRequest, IssueModelResponse>(
            GitHubEndpoints.RepoIssues, IssueGenerator.CreateRandom("E2E missing-repo"),
            RepoParam(owner, GitHubEndpoints.NonExistentRepoName));

        response.ShouldHaveError(HttpStatusCode.NotFound, GitHubErrors.NotFound);
    }

    [Test]
    [Category("Negative")]
    [Description("E2E-10.12 PATCH dynamic non-existent issue number (maxId+Offset) → 404 (OB §19)")]
    public async Task Issues_PatchNonExistentIssue_Returns404()
    {
        var issues = await Get<List<IssueModelResponse>>(
            GitHubEndpoints.RepoIssues, [.. TestRepoParam(), .. StateParam(GitHubEndpoints.StateAll)]);
        issues.ShouldHaveStatusCode(HttpStatusCode.OK);

        var latestNumber = issues.Data!.Count > 0
            ? issues.Data.Max(issue => issue.Number)
            : GitHubEndpoints.NonExistentStaticId;
        var nonExistentNumber = latestNumber + GitHubEndpoints.NonExistentIdOffset;

        var response = await Patch<UpdateIssueModelRequest, IssueModelResponse>(
            GitHubEndpoints.RepoIssueById, IssueGenerator.Close(), IssueParams(nonExistentNumber));

        response.ShouldHaveStatusCode(HttpStatusCode.NotFound);
    }

    [Test]
    [Category("Negative")]
    [Description("E2E-10.13 PATCH title:null → 422, optional fields must be omitted (OB §19)")]
    public async Task Issues_PatchNullTitle_Returns422()
    {
        var created = await CreateIssueTrackedAsync(
            IssueGenerator.CreateRandom("E2E null-title patch"), _createdIssueNumbers);

        var body = new Dictionary<string, object?> { [JsonFields.Title] = null };

        var response = await Patch<Dictionary<string, object?>, IssueModelResponse>(
            GitHubEndpoints.RepoIssueById, body, IssueParams(created.Number));

        response.ShouldHaveStatusCode(HttpStatusCode.UnprocessableEntity);
    }

    [Test]
    [Category("Regression")]
    [Description("E2E-10.14 PATCH state=\"bogus\" → 200, state unchanged (OB §19)")]
    public async Task Issues_PatchUnrecognizedState_ValueIgnored()
    {
        var created = await CreateIssueTrackedAsync(
            IssueGenerator.CreateRandom("E2E bogus-state"), _createdIssueNumbers);

        var patched = await PatchIssueStateAsync(created.Number, GitHubEndpoints.StateInvalid);
        patched.State.Should().Be(GitHubEndpoints.StateOpen,
            "an unrecognized state value must be silently ignored (OB §19)");

        await AssertIssueStateAsync(created.Number, GitHubEndpoints.StateOpen,
            "the ignored state value must leave the persisted issue open (OB §19)");
    }

    [Test]
    [Category("Regression")]
    [Description("E2E-10.15 Three concurrent creates → all 201 with unique numbers → close all in teardown")]
    public async Task Issues_ConcurrentCreates_ReturnUniqueNumbers()
    {
        var responses = await Task.WhenAll(
            Post<CreateIssueModelRequest, IssueModelResponse>(
                GitHubEndpoints.RepoIssues, IssueGenerator.CreateRandom("E2E concurrent alpha"), TestRepoParam()),
            Post<CreateIssueModelRequest, IssueModelResponse>(
                GitHubEndpoints.RepoIssues, IssueGenerator.CreateRandom("E2E concurrent beta"), TestRepoParam()),
            Post<CreateIssueModelRequest, IssueModelResponse>(
                GitHubEndpoints.RepoIssues, IssueGenerator.CreateRandom("E2E concurrent gamma"), TestRepoParam()));

        foreach (var response in responses)
        {
            response.ShouldHaveStatusCode(HttpStatusCode.Created);
            _createdIssueNumbers.Add(response.Data!.Number);
        }

        responses.Select(response => response.Data!.Number).Should().OnlyHaveUniqueItems();
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        foreach (var issueNumber in _createdIssueNumbers)
        {
            await CleanupIssueAsync(issueNumber);
        }
    }
}
