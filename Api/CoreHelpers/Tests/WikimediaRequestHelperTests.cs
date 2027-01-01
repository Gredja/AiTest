using System.Net;
using Core.Helpers;
using Core.Models.Wikimedia;
using FluentAssertions;
using RestSharp;

namespace Api.CoreHelpers.Tests;

[TestFixture]
[Category("Core")]
public class WikimediaRequestHelperTests
{
    private HttpListener _listener;
    private readonly List<int> _requestedDelays = [];
    private readonly List<int> _requestCount = [];
    private readonly List<string> _requestBodies = [];
    private int _port;

    private sealed class TestableWikimediaHelper : WikimediaRequestHelper
    {
        private readonly WikimediaRequestHelperTests _owner;

        public TestableWikimediaHelper(WikimediaRequestHelperTests owner) => _owner = owner;

        public void UseLocal(Uri baseUri) => Client = new RestClient(baseUri);

        public Task<RestResponse<T>> GetLocal<T>() => Get<T>("r");

        public Task<RestResponse<T>> PostFormLocal<T>() =>
            PostForm<T>("r", [ParamHelper.Query("a", "b")]);

        public Task PaceLocal() => PaceBeforeTestAsync();

        protected override Task WaitForDelayAsync(int delayMs)
        {
            _owner._requestedDelays.Add(delayMs);
            return Task.CompletedTask;
        }
    }

    [SetUp]
    public void StartListener()
    {
        _port = GetFreePort();
        _requestedDelays.Clear();
        _requestCount.Clear();
        _requestBodies.Clear();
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
    [Description("Rate-limited GET retries after 429 and returns the eventual 200 (OB rate-limit contract)")]
    public async Task Get_RetriesOn429ThenReturnsSuccess()
    {
        var statuses = new Queue<HttpStatusCode>([HttpStatusCode.TooManyRequests, HttpStatusCode.OK]);
        _ = RespondLoopAsync("{\"error\":{\"code\":\"ok\",\"info\":\"done\"}}", statuses);

        var helper = new TestableWikimediaHelper(this);
        helper.UseLocal(new Uri($"http://127.0.0.1:{_port}/"));

        var response = await helper.GetLocal<ApiErrorModelResponse>();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Data!.Error.Code.Should().Be("ok");
        _requestCount.Should().HaveCount(2);
        _requestedDelays.Should().ContainSingle().Which.Should().Be(5000);
    }

    [Test]
    [Description("Persistent 429 exhausts the backoff schedule and returns the last 429")]
    public async Task Get_Persistent429ExhaustsRetries()
    {
        var statuses = new Queue<HttpStatusCode>(Enumerable.Repeat(HttpStatusCode.TooManyRequests, 10));
        _ = RespondLoopAsync("{\"error\":{\"code\":\"rate\",\"info\":\"limited\"}}", statuses);

        var helper = new TestableWikimediaHelper(this);
        helper.UseLocal(new Uri($"http://127.0.0.1:{_port}/"));

        var response = await helper.GetLocal<ApiErrorModelResponse>();

        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        _requestCount.Should().HaveCount(5, "4 backoff steps + the initial attempt");
        _requestedDelays.Should().Equal(5000, 15000, 30000, 60000);
    }

    [Test]
    [Description("PostForm shares the 429 retry path")]
    public async Task PostForm_RetriesOn429ThenReturnsSuccess()
    {
        var statuses = new Queue<HttpStatusCode>([HttpStatusCode.TooManyRequests, HttpStatusCode.OK]);
        _ = RespondLoopAsync("{\"error\":{\"code\":\"ok\",\"info\":\"done\"}}", statuses);

        var helper = new TestableWikimediaHelper(this);
        helper.UseLocal(new Uri($"http://127.0.0.1:{_port}/"));

        var response = await helper.PostFormLocal<ApiErrorModelResponse>();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        _requestCount.Should().HaveCount(2);
    }

    [Test]
    [Description("Test pacing requests the configured inter-test delay through the seam")]
    public async Task Pace_RequestsConfiguredDelay()
    {
        var helper = new TestableWikimediaHelper(this);

        await helper.PaceLocal();

        _requestedDelays.Should().ContainSingle().Which.Should().Be(2000);
    }

    [Test]
    [Description("PostForm persists the 429 backoff schedule under rate limiting")]
    public async Task PostForm_Persistent429ExhaustsRetries()
    {
        var statuses = new Queue<HttpStatusCode>(Enumerable.Repeat(HttpStatusCode.TooManyRequests, 10));
        _ = RespondLoopAsync("{\"error\":{\"code\":\"rate\",\"info\":\"limited\"}}", statuses);

        var helper = new TestableWikimediaHelper(this);
        helper.UseLocal(new Uri($"http://127.0.0.1:{_port}/"));

        var response = await helper.PostFormLocal<ApiErrorModelResponse>();

        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        _requestCount.Should().HaveCount(5, "4 backoff steps + the initial attempt");
        _requestedDelays.Should().Equal(5000, 15000, 30000, 60000);
    }

    [Test]
    [Description("PostForm serializes form fields into the request body")]
    public async Task PostForm_SendsFormFieldsInBody()
    {
        var statuses = new Queue<HttpStatusCode>([HttpStatusCode.OK]);
        _ = RespondLoopAsync("{\"error\":{\"code\":\"ok\",\"info\":\"done\"}}", statuses);

        var helper = new TestableWikimediaHelper(this);
        helper.UseLocal(new Uri($"http://127.0.0.1:{_port}/"));

        var response = await helper.PostFormLocal<ApiErrorModelResponse>();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        _requestBodies.Should().ContainSingle().Which.Should().Contain("a=b");
    }

    [Test]
    [Description("PostForm renders a null form value as an empty value")]
    public async Task PostForm_NullFormValueRendersEmpty()
    {
        var statuses = new Queue<HttpStatusCode>([HttpStatusCode.OK]);
        _ = RespondLoopAsync("{\"error\":{\"code\":\"ok\",\"info\":\"done\"}}", statuses);

        var helper = new TestableNullValueHelper(this);
        helper.UseLocal(new Uri($"http://127.0.0.1:{_port}/"));

        var response = await helper.PostFormLocal<ApiErrorModelResponse>();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        _requestBodies.Should().ContainSingle().Which.Should().Be("k=");
    }

    private sealed class TestableNullValueHelper : WikimediaRequestHelper
    {
        private readonly WikimediaRequestHelperTests _owner;

        public TestableNullValueHelper(WikimediaRequestHelperTests owner) => _owner = owner;

        public void UseLocal(Uri baseUri) => Client = new RestClient(baseUri);

        public Task<RestResponse<T>> PostFormLocal<T>() =>
            PostForm<T>("r", [ParamHelper.Query("k", null)]);

        protected override Task WaitForDelayAsync(int delayMs)
        {
            _owner._requestedDelays.Add(delayMs);
            return Task.CompletedTask;
        }
    }
    private async Task RespondLoopAsync(string body, Queue<HttpStatusCode> statuses)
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

            _requestCount.Add(1);
            using (var reader = new System.IO.StreamReader(context.Request.InputStream, System.Text.Encoding.UTF8))
            {
                _requestBodies.Add(reader.ReadToEnd());
            }
            var status = statuses.Count > 0 ? statuses.Dequeue() : HttpStatusCode.OK;
            context.Response.StatusCode = (int)status;
            var bytes = System.Text.Encoding.UTF8.GetBytes(body);
            context.Response.ContentType = "application/json";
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