using Core.Models.JsonPlaceholder;
using Core.Generators;
using Core.Generators.JsonPlaceholder;
using Core.Config;
using Core.Helpers;
using System.Diagnostics;
using System.Net;
using FluentAssertions;
using RestSharp;
using static Core.Helpers.ParamHelper;
using static Api.JsonPlaceholder.Helpers.JsonPlaceholderTestData;

namespace Api.JsonPlaceholder.Posts;

[TestFixture]
[AllureNUnit]
[Category("JsonPlaceholder")]
public class CreatePostTests : JsonPlaceholderRequestHelper
{
    private const int TestUserId = 1;
    private const int WrongFieldTypeValue = 123;
    private const string IgnoreMissingFieldsBug = "JsonPlaceholder mock: accepts any body — missing required fields still return 201 — Bug: documentation/Bugs/JsonPlaceholder/JP-001-create-post-accepts-empty-body.md";
    private const string SpecialCharsTitle = "Test special chars: <>&\"";
    private const string SpecialCharsBody = "Test body special chars: <>&\"";
    private const string NonObjectJson = "\"just-a-string\"";
    private const string NotANumberUserId = "not-a-number";

    [Test]
    [Category("HealthCheck")]
    [Description("4.1 POST returns 201 Created")]
    public async Task CreatePost_ReturnsCreated()
    {
        var response = await Post<PostModelRequest, PostModelResponse>(JsonPlaceholderEndpoints.Posts, PostGenerator.Create(TestUserId));

        response.ShouldHaveStatusCode(HttpStatusCode.Created);
    }

    [Test]
    [Category("Regression")]
    [Description("4.2 Response has valid fields")]
    public async Task CreatePost_HasValidFields()
    {
        var response = await Post<PostModelRequest, PostModelResponse>(JsonPlaceholderEndpoints.Posts, PostGenerator.Create(TestUserId));

        response.ShouldHaveStatusCode(HttpStatusCode.Created);
        response.Data!.ShouldHaveValidFields();
    }

    [Test]
    [Category("Smoke")]
    [Description("4.3 Response contains correct data")]
    public async Task CreatePost_ReturnsCorrectData()
    {
        var testPost = PostGenerator.Create(TestUserId);
        var response = await Post<PostModelRequest, PostModelResponse>(JsonPlaceholderEndpoints.Posts, testPost);

        response.ShouldHaveStatusCode(HttpStatusCode.Created);
        response.Data!.ShouldMatchRequest(testPost);
    }

    [Test]
    [Category("Smoke")]
    [Description("4.4 Response has generated ID")]
    public async Task CreatePost_HasGeneratedId()
    {
        var response = await Post<PostModelRequest, PostModelResponse>(JsonPlaceholderEndpoints.Posts, PostGenerator.Create(TestUserId));

        response.ShouldHaveStatusCode(HttpStatusCode.Created);
        response.Data!.Id.Should().BeGreaterThan(0);
    }

    [Test]
    [Ignore("JsonPlaceholder mock: accepts any body, returns 201 even for empty request — Bug: documentation/Bugs/JsonPlaceholder/JP-001-create-post-accepts-empty-body.md")]
    [Category("Negative")]
    [Description("4.7 Empty body returns error")]
    public async Task CreatePost_EmptyBody_ReturnsError()
    {
        var emptyPost = PostGenerator.Empty();
        var response = await Post<PostModelRequest, PostModelResponse>(JsonPlaceholderEndpoints.Posts, emptyPost);

        response.ShouldHaveStatusCode(HttpStatusCode.BadRequest);
    }

    [Test]
    [Category("Smoke")]
    [Description("4.8 Special chars in title are accepted")]
    public async Task CreatePost_SpecialCharsInTitle_ReturnsCreated()
    {
        var specialPost = PostGenerator.Create(TestUserId, SpecialCharsTitle);
        var response = await Post<PostModelRequest, PostModelResponse>(JsonPlaceholderEndpoints.Posts, specialPost);

        response.ShouldHaveStatusCode(HttpStatusCode.Created);
        response.Data!.Title.Should().Be(SpecialCharsTitle);
    }

    [Test]
    [Ignore(IgnoreMissingFieldsBug)]
    [Category("Negative")]
    [Description("4.9 POST without title returns 400")]
    public async Task CreatePost_MissingTitle_ReturnsBadRequest()
    {
        var post = new Dictionary<string, object> { [JsonFields.Body] = SampleBody, [JsonFields.UserId] = TestUserId };
        var response = await Post<Dictionary<string, object>, PostModelResponse>(JsonPlaceholderEndpoints.Posts, post);

        response.ShouldHaveStatusCode(HttpStatusCode.BadRequest);
    }

    [Test]
    [Ignore(IgnoreMissingFieldsBug)]
    [Category("Negative")]
    [Description("4.10 POST without body returns 400")]
    public async Task CreatePost_MissingBody_ReturnsBadRequest()
    {
        var post = new Dictionary<string, object> { [JsonFields.Title] = SampleTitle, [JsonFields.UserId] = TestUserId };
        var response = await Post<Dictionary<string, object>, PostModelResponse>(JsonPlaceholderEndpoints.Posts, post);

        response.ShouldHaveStatusCode(HttpStatusCode.BadRequest);
    }

    [Test]
    [Ignore(IgnoreMissingFieldsBug)]
    [Category("Negative")]
    [Description("4.11 POST without userId returns 400")]
    public async Task CreatePost_MissingUserId_ReturnsBadRequest()
    {
        var post = new Dictionary<string, object> { [JsonFields.Title] = SampleTitle, [JsonFields.Body] = SampleBody };
        var response = await Post<Dictionary<string, object>, PostModelResponse>(JsonPlaceholderEndpoints.Posts, post);

        response.ShouldHaveStatusCode(HttpStatusCode.BadRequest);
    }

    [Test]
    [Ignore("JsonPlaceholder mock: accepts any body — wrong field types still return 201 — Bug: documentation/Bugs/JsonPlaceholder/JP-001-create-post-accepts-empty-body.md")]
    [Category("Negative")]
    [Description("4.12 POST with wrong field types returns 400")]
    public async Task CreatePost_WrongFieldTypes_ReturnsBadRequest()
    {
        var post = new Dictionary<string, object> { [JsonFields.Title] = WrongFieldTypeValue, [JsonFields.Body] = true, [JsonFields.UserId] = NotANumberUserId };
        var response = await Post<Dictionary<string, object>, PostModelResponse>(JsonPlaceholderEndpoints.Posts, post);

        response.ShouldHaveStatusCode(HttpStatusCode.BadRequest);
    }

    [Test]
    [Category("Negative")]
    [Description("4.13 POST with malformed JSON returns 500")]
    public async Task CreatePost_MalformedJson_ReturnsInternalServerError()
    {
        var request = new RestRequest(JsonPlaceholderEndpoints.Posts, Method.Post);
        request.AddStringBody(MalformedJson, ContentType.Json);

        var response = await Client.ExecuteAsync(request);

        response.ShouldHaveStatusCode(HttpStatusCode.InternalServerError);
    }

    [Test]
    [Category("Negative")]
    [Description("4.14 POST with non-object JSON returns 500")]
    public async Task CreatePost_NonObjectJson_ReturnsInternalServerError()
    {
        var request = new RestRequest(JsonPlaceholderEndpoints.Posts, Method.Post);
        request.AddStringBody(NonObjectJson, ContentType.Json);

        var response = await Client.ExecuteAsync(request);

        response.ShouldHaveStatusCode(HttpStatusCode.InternalServerError);
    }

    [Test]
    [Ignore("JsonPlaceholder mock: POST does not persist — GET never returns the created record (GET /posts/{id} → 404), documented mock behavior — see Rules/test-practices.md → Read-after-write visibility (fake-API exception)")]
    [Category("Performance")]
    [Description("4.15 Created post becomes visible within max response time")]
    public async Task CreatePost_RecordVisibleWithinTimeLimit()
    {
        var created = await Post<PostModelRequest, PostModelResponse>(JsonPlaceholderEndpoints.Posts, PostGenerator.Create(TestUserId));
        created.ShouldHaveStatusCode(HttpStatusCode.Created);

        var result = await WaitHelper.WaitUntilAsync(
            () => Get<PostModelResponse>(JsonPlaceholderEndpoints.PostsById, IdParam(created.Data!.Id)),
            response => response.StatusCode == HttpStatusCode.OK && response.Data is not null,
            timeout: TimeSpan.FromMilliseconds(TestConfig.MaxResponseTimeMs));

        AssertHelper.ShouldBeVisibleWithinTimeout(
            result,
            $"created post not visible within {TestConfig.MaxResponseTimeMs} ms");
    }

    [Test]
    [Category("ContractCheck")]
    [Description("19.1 Response matches expected model schema")]
    public async Task CreatePost_ResponseMatchesContract()
    {
        var response = await Post<PostModelRequest, PostModelResponse>(JsonPlaceholderEndpoints.Posts, PostGenerator.Create(TestUserId));

        response.ShouldHaveStatusCode(HttpStatusCode.Created);
        response.Data!.ShouldHaveValidContract();
    }

    [Test]
    [Category("Smoke")]
    [Description("19.2 Content-Type is application/json")]
    public async Task CreatePost_ContentTypeIsJson()
    {
        var response = await Post<PostModelRequest, PostModelResponse>(JsonPlaceholderEndpoints.Posts, PostGenerator.Create(TestUserId));

        response.ShouldHaveStatusCode(HttpStatusCode.Created);
        response.ContentType.Should().Contain(AssertHelper.JsonContentType);
    }

    [Test]
    [Category("Performance")]
    [Description("19.3 Response time < 5 seconds")]
    public async Task CreatePost_ResponseTimeIsAcceptable()
    {
        var stopwatch = Stopwatch.StartNew();
        var response = await Post<PostModelRequest, PostModelResponse>(JsonPlaceholderEndpoints.Posts, PostGenerator.Create(TestUserId));
        stopwatch.Stop();

        response.ShouldHaveStatusCode(HttpStatusCode.Created);
        AssertHelper.ShouldBeWithinResponseBudget(stopwatch.ElapsedMilliseconds);
    }

    [Test]
    [Category("Regression")]
    [Description("19.4 POST assigns mock id 101")]
    public async Task CreatePost_ReturnsMockAssignedId()
    {
        var response = await Post<PostModelRequest, PostModelResponse>(JsonPlaceholderEndpoints.Posts, PostGenerator.Create(TestUserId));

        response.ShouldHaveStatusCode(HttpStatusCode.Created);
        response.Data!.Id.Should().Be(JsonPlaceholderEndpoints.ExpectedCreatedPostId);
    }

    [Test]
    [Category("Smoke")]
    [Description("19.5 Special chars in body are accepted")]
    public async Task CreatePost_SpecialCharsInBody_ReturnsCreated()
    {
        var specialPost = PostGenerator.Create(TestUserId, DataGenerator.RandomTitle("Post"), SpecialCharsBody);
        var response = await Post<PostModelRequest, PostModelResponse>(JsonPlaceholderEndpoints.Posts, specialPost);

        response.ShouldHaveStatusCode(HttpStatusCode.Created);
        response.Data!.Body.Should().Be(SpecialCharsBody);
    }
}
