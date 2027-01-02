using System.Collections.Specialized;
using System.Net;
using System.Net.Security;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Core.Config;
using Core.Helpers;
using FluentAssertions;
using RestSharp;

namespace Api.CoreHelpers;

[TestFixture]
[AllureNUnit]
[Category("Core")]
public class RequestHelperTests
{
    private const string ContentTypeHeader = "Content-Type";
    private const string LanguageHeader = "X-Lang";
    private const string AuthorizationHeader = "Authorization";
    private const string ContentTypeValue = "application/json;charset=utf-8";
    private const string LanguageValue = "en_GB";
    private const string OfflineToken = "offline-token";
    private const string BearerPrefix = "Bearer";

    private HttpListener _listener;
    private NameValueCollection _lastHeaders = new();
    private string _lastUrl = string.Empty;
    private string _lastBody = string.Empty;
    private int _port;

    private sealed class TestableRequestHelper : RequestHelper
    {
        public int TokenReadCount { get; private set; }

        public string? TokenToReturn { get; set; }

        public void UseLocal(Uri baseUri) => Client = new RestClient(baseUri);

        public void UseGitHubClient() => UseGitHub();

        public Task<RestResponse<T>> GetLocal<T>(
            string endpoint,
            List<RequestDictionaryModel>? additionalParams = null) =>
            Get<T>(endpoint, additionalParams);

        public Task<RestResponse<TResponse>> PostLocal<TRequest, TResponse>(
            string endpoint,
            TRequest body,
            List<RequestDictionaryModel>? additionalParams = null)
            where TRequest : class =>
            Post<TRequest, TResponse>(endpoint, body, additionalParams);

        public Task<RestResponse<T>> DeleteLocal<T>(
            string endpoint,
            List<RequestDictionaryModel>? additionalParams = null) =>
            Delete<T>(endpoint, additionalParams);

        protected override string? GitHubAuthToken
        {
            get
            {
                TokenReadCount++;
                return TokenToReturn;
            }
        }
    }

    private sealed class TestRequestBody
    {
        public string? Title { get; set; }
    }

    private sealed class NullToStringValue
    {
        public override string ToString() => null!;
    }

    private sealed class TestResponse
    {
        public string? Status { get; set; }
    }

    [SetUp]
    public void StartListener()
    {
        _port = GetFreePort();
        _lastHeaders = new NameValueCollection();
        _lastUrl = string.Empty;
        _lastBody = string.Empty;
        _listener = new HttpListener();
        _listener.Prefixes.Add($"http://127.0.0.1:{_port}/");
        _listener.Start();
    }

    [TearDown]
    public void StopListener()
    {
        _listener.Close();
    }

    [Test]
    [Description("GET carries the default Content-Type and X-Lang headers")]
    [Category("Regression")]
    public async Task Get_AddsDefaultHeaders()
    {
        _ = RespondOkAsync();
        var helper = new TestableRequestHelper();
        helper.UseLocal(LocalBaseUri());

        var response = await helper.GetLocal<TestResponse>("r");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        _lastHeaders[ContentTypeHeader].Should().Be(ContentTypeValue);
        _lastHeaders[LanguageHeader].Should().Be(LanguageValue);
    }

    [Test]
    [Description("GET forwards query parameters from the additional-params list")]
    [Category("Regression")]
    public async Task Get_WithQueryParameter_SendsParameter()
    {
        _ = RespondOkAsync();
        var helper = new TestableRequestHelper();
        helper.UseLocal(LocalBaseUri());

        await helper.GetLocal<TestResponse>("r", [ParamHelper.Query("page", 2)]);

        _lastUrl.Should().Contain("page=2");
    }

    [Test]
    [Description("GET forwards header parameters from the additional-params list")]
    [Category("Regression")]
    public async Task Get_WithHeaderParameter_SendsHeader()
    {
        _ = RespondOkAsync();
        var helper = new TestableRequestHelper();
        helper.UseLocal(LocalBaseUri());

        await helper.GetLocal<TestResponse>("r", [ParamHelper.Header("X-Test-Param", "probe")]);

        _lastHeaders["X-Test-Param"].Should().Be("probe");
    }

    [Test]
    [Description("GET forwards URL-segment parameters from the additional-params list")]
    [Category("Regression")]
    public async Task Get_WithUrlSegmentParameter_SubstitutesSegment()
    {
        _ = RespondOkAsync();
        var helper = new TestableRequestHelper();
        helper.UseLocal(LocalBaseUri());

        await helper.GetLocal<TestResponse>("items/{id}", ParamHelper.IdParam(7));

        _lastUrl.Should().EndWith("/items/7");
    }

    [Test]
    [Description("A null header value is sent as an empty header")]
    [Category("Regression")]
    public async Task Get_WithNullHeaderValue_SendsEmptyHeader()
    {
        _ = RespondOkAsync();
        var helper = new TestableRequestHelper();
        helper.UseLocal(LocalBaseUri());

        await helper.GetLocal<TestResponse>("r", [ParamHelper.Header("X-Null-Param", null)]);

        _lastHeaders["X-Null-Param"].Should().BeEmpty();
    }

    [Test]
    [Description("A null URL-segment value substitutes an empty segment")]
    [Category("Regression")]
    public async Task Get_WithNullUrlSegmentValue_SubstitutesEmptySegment()
    {
        _ = RespondOkAsync();
        var helper = new TestableRequestHelper();
        helper.UseLocal(LocalBaseUri());

        await helper.GetLocal<TestResponse>("items/{id}", [ParamHelper.UrlSegment("id", null)]);

        _lastUrl.Should().EndWith("/items/");
    }

    [Test]
    [Description("A header value whose ToString returns null is sent as an empty header")]
    [Category("Regression")]
    public async Task Get_WithNullToStringHeaderValue_SendsEmptyHeader()
    {
        _ = RespondOkAsync();
        var helper = new TestableRequestHelper();
        helper.UseLocal(LocalBaseUri());

        await helper.GetLocal<TestResponse>("r", [ParamHelper.Header("X-Null-ToString", new NullToStringValue())]);

        _lastHeaders["X-Null-ToString"].Should().BeEmpty();
    }

    [Test]
    [Description("A URL-segment value whose ToString returns null substitutes an empty segment")]
    [Category("Regression")]
    public async Task Get_WithNullToStringUrlSegment_SubstitutesEmptySegment()
    {
        _ = RespondOkAsync();
        var helper = new TestableRequestHelper();
        helper.UseLocal(LocalBaseUri());

        await helper.GetLocal<TestResponse>(
            "items/{id}", [ParamHelper.UrlSegment("id", new NullToStringValue())]);

        _lastUrl.Should().EndWith("/items/");
    }

    [Test]
    [Description("Non-GitHub request omits Authorization and never resolves the token")]
    [Category("Regression")]
    public async Task Get_NonGitHubClient_OmitsAuthorizationAndSkipsTokenRead()
    {
        _ = RespondOkAsync();
        var helper = new TestableRequestHelper();
        helper.UseLocal(LocalBaseUri());
        helper.TokenToReturn = OfflineToken;

        await helper.GetLocal<TestResponse>("r");

        _lastHeaders[AuthorizationHeader].Should().BeNull();
        helper.TokenReadCount.Should().Be(0, "non-GitHub requests must not resolve the secret");
    }

    [Test]
    [Description("GitHub client with a token adds Authorization: Bearer to the request")]
    [Category("Regression")]
    public async Task Get_GitHubClientWithToken_AddsAuthorizationHeader()
    {
        _ = RespondOkAsync();
        var helper = new TestableRequestHelper();
        helper.UseGitHubClient();
        helper.TokenToReturn = OfflineToken;

        await helper.GetLocal<TestResponse>(AbsoluteLocalUrl());

        _lastHeaders[AuthorizationHeader].Should().Be($"{BearerPrefix} {OfflineToken}");
    }

    [Test]
    [Description("GitHub client with an empty token omits the Authorization header")]
    [Category("Regression")]
    public async Task Get_GitHubClientWithEmptyToken_OmitsAuthorizationHeader()
    {
        _ = RespondOkAsync();
        var helper = new TestableRequestHelper();
        helper.UseGitHubClient();
        helper.TokenToReturn = string.Empty;

        await helper.GetLocal<TestResponse>(AbsoluteLocalUrl());

        _lastHeaders[AuthorizationHeader].Should().BeNull();
    }

    [Test]
    [Description("POST sends the JSON body and the default headers")]
    [Category("Regression")]
    public async Task Post_SendsJsonBodyAndDefaultHeaders()
    {
        _ = RespondOkAsync();
        var helper = new TestableRequestHelper();
        helper.UseLocal(LocalBaseUri());
        var body = new TestRequestBody { Title = "offline-title" };

        var response = await helper.PostLocal<TestRequestBody, TestResponse>("r", body);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        _lastBody.Should().Contain("offline-title");
        _lastHeaders[LanguageHeader].Should().Be(LanguageValue);
    }

    [Test]
    [Description("POST forwards query parameters from the additional-params list")]
    [Category("Regression")]
    public async Task Post_WithQueryParameter_SendsParameter()
    {
        _ = RespondOkAsync();
        var helper = new TestableRequestHelper();
        helper.UseLocal(LocalBaseUri());
        var body = new TestRequestBody { Title = "offline-title" };

        await helper.PostLocal<TestRequestBody, TestResponse>("r", body, [ParamHelper.Query("draft", "true")]);

        _lastBody.Should().Contain("name=\"draft\"");
    }

    [Test]
    [Description("DELETE forwards query parameters and the default headers")]
    [Category("Regression")]
    public async Task Delete_WithQueryParameter_SendsParameterAndHeaders()
    {
        _ = RespondOkAsync();
        var helper = new TestableRequestHelper();
        helper.UseLocal(LocalBaseUri());

        var response = await helper.DeleteLocal<TestResponse>("r", [ParamHelper.Query("force", "true")]);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        _lastUrl.Should().Contain("force=true");
        _lastHeaders[LanguageHeader].Should().Be(LanguageValue);
    }

    [Test]
    [Description("GitHub client POST carries the Authorization header like GET does")]
    [Category("Regression")]
    public async Task Post_GitHubClientWithToken_AddsAuthorizationHeader()
    {
        _ = RespondOkAsync();
        var helper = new TestableRequestHelper();
        helper.UseGitHubClient();
        helper.TokenToReturn = OfflineToken;
        var body = new TestRequestBody { Title = "offline-title" };

        await helper.PostLocal<TestRequestBody, TestResponse>(AbsoluteLocalUrl(), body);

        _lastHeaders[AuthorizationHeader].Should().Be($"{BearerPrefix} {OfflineToken}");
    }

    [Test]
    [Description("CreateClient wires the certificate-validation callback when SkipSslValidation is on")]
    [Category("Regression")]
    public void CreateClient_WhenSslValidationSkipped_SetsCertificateValidationCallback()
    {
        var rootField = typeof(TestConfig).GetField("_root", BindingFlags.NonPublic | BindingFlags.Static);
        rootField.Should().NotBeNull("TestConfig stores its settings root in a private static field");
        var lazy = (Lazy<JsonDocument>)rootField!.GetValue(null)!;
        var originalDocument = lazy.Value;
        var cachedValueField = typeof(Lazy<JsonDocument>)
            .GetFields(BindingFlags.NonPublic | BindingFlags.Instance)
            .Single(field => field.GetValue(lazy) is JsonDocument);
        var skipDocument = JsonDocument.Parse("{\"SkipSslValidation\":true}");
        try
        {
            cachedValueField.SetValue(lazy, skipDocument);

            var createClient = typeof(RequestHelper).GetMethod(
                "CreateClient",
                BindingFlags.NonPublic | BindingFlags.Static);
            createClient.Should().NotBeNull();
            var client = createClient!.Invoke(null, ["https://127.0.0.1:1/"]) as RestClient;

            client.Should().NotBeNull();
            var callback = client!.Options.RemoteCertificateValidationCallback;
            callback.Should().NotBeNull();
            callback!.Invoke(null!, null, null, SslPolicyErrors.None).Should().BeTrue();
        }
        finally
        {
            cachedValueField.SetValue(lazy, originalDocument);
        }
    }

    private Uri LocalBaseUri() => new($"http://127.0.0.1:{_port}/");

    private string AbsoluteLocalUrl() => $"http://127.0.0.1:{_port}/r";

    private async Task RespondOkAsync()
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

            _lastUrl = context.Request.Url?.ToString() ?? string.Empty;
            _lastHeaders = context.Request.Headers;
            using (var reader = new StreamReader(context.Request.InputStream, Encoding.UTF8))
            {
                _lastBody = reader.ReadToEnd();
            }

            context.Response.StatusCode = (int)HttpStatusCode.OK;
            context.Response.ContentType = "application/json";
            var bytes = Encoding.UTF8.GetBytes("{\"status\":\"ok\"}");
            await context.Response.OutputStream.WriteAsync(bytes);
            context.Response.Close();
        }
    }

    private static int GetFreePort()
    {
        var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();

        return port;
    }
}
