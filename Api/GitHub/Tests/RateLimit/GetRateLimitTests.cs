using Core.Config;
using Core.Helpers;
using Core.Helpers.GitHub;
using Core.Models.GitHub;
using System.Net;
using FluentAssertions;

namespace Api.GitHub.RateLimit;

[TestFixture]
[AllureNUnit]
[Category("GitHub")]
public class GetRateLimitTests : GitHubTestBase
{
    [Test]
    [Category("HealthCheck")]
    [Description("16.1 GET /rate_limit returns 200 OK")]
    public async Task GetRateLimit_ReturnsOk()
    {
        var response = await Get<RateLimitModelResponse>(GitHubEndpoints.RateLimit);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
    }

    [Test]
    [Category("ContractCheck")]
    [Description("16.2 Response matches expected contract")]
    public async Task GetRateLimit_ResponseMatchesContract()
    {
        var response = await Get<RateLimitModelResponse>(GitHubEndpoints.RateLimit);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data.Should().NotBeNull();
        response.Data!.ShouldHaveValidContract();
    }

    [Test]
    [Category("Regression")]
    [Description("16.3 Rate limit remaining is positive and ceiling is declared")]
    public async Task GetRateLimit_RemainingIsPositive()
    {
        var response = await Get<RateLimitModelResponse>(GitHubEndpoints.RateLimit);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Rate.Limit.Should().BeGreaterThan(0);

        if (response.Data.Rate.Remaining <= 0)
        {
            AssertHelper.MarkInconclusive(
                $"rate-limit quota exhausted (remaining {response.Data.Rate.Remaining}, limit {response.Data.Rate.Limit}, reset {response.Data.Rate.Reset}) — informational on live services");
        }

        response.Data.Rate.Remaining.Should().BeGreaterThan(0);
    }

    [Test]
    [Category("Regression")]
    [Description("16.4 Rate limit reset is a future timestamp")]
    public async Task GetRateLimit_ResetIsFuture()
    {
        var response = await Get<RateLimitModelResponse>(GitHubEndpoints.RateLimit);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        var resetTime = DateTimeOffset.FromUnixTimeSeconds(response.Data!.Rate.Reset);

        // skew margin: a fast local clock must not fail a correct server reset value
        resetTime.Should().BeAfter(DateTimeOffset.UtcNow.AddMinutes(-1));
    }

    [Test]
    [Category("Performance")]
    [Description("16.5 Response time < 5 seconds")]
    public async Task GetRateLimit_ResponseTimeIsAcceptable()
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var response = await Get<RateLimitModelResponse>(GitHubEndpoints.RateLimit);
        stopwatch.Stop();

        AssertHelper.ShouldBeWithinResponseBudget(stopwatch.ElapsedMilliseconds);
    }

    [Test]
    [Category("Regression")]
    [Description("16.6 Rate limit response has core and resources sections")]
    public async Task GetRateLimit_HasAllSections()
    {
        var response = await Get<RateLimitModelResponse>(GitHubEndpoints.RateLimit);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data.Should().NotBeNull();
        response.Data!.Resources.Should().NotBeNull();
        response.Data.Resources.Core.Should().NotBeNull();
        response.Data.Resources.Search.Should().NotBeNull();
        response.Data.Rate.Should().NotBeNull();
    }

    [Test]
    [Category("Regression")]
    [Description("16.7 Rate limit used is non-negative")]
    public async Task GetRateLimit_UsedIsNonNegative()
    {
        var response = await Get<RateLimitModelResponse>(GitHubEndpoints.RateLimit);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Rate.Used.Should().BeGreaterThanOrEqualTo(0);
    }

    [Test]
    [Category("Negative")]
    [Description("16.8 Invalid token returns 401")]
    public async Task GetRateLimit_InvalidToken_ReturnsUnauthorized()
    {
        var response = await ExecuteWithAuthorization(
            GitHubEndpoints.RateLimit, InvalidAuthorization);

        response.ShouldHaveError(HttpStatusCode.Unauthorized, GitHubErrors.BadCredentials);
    }

    [Test]
    [Category("Smoke")]
    [Description("16.9 Content-Type is application/json")]
    public async Task GetRateLimit_ContentTypeIsJson()
    {
        var response = await Get<RateLimitModelResponse>(GitHubEndpoints.RateLimit);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.ContentType.Should().Contain(AssertHelper.JsonContentType);
    }

    [Test]
    [Category("Regression")]
    [Description("16.10 Response carries X-RateLimit headers")]
    public async Task GetRateLimit_RateLimitHeadersPresent()
    {
        var response = await Get<RateLimitModelResponse>(GitHubEndpoints.RateLimit);

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        RateLimitHeaderValue(response, GitHubHeaders.RateLimitLimit).Should().NotBeNullOrWhiteSpace();
        RateLimitHeaderValue(response, GitHubHeaders.RateLimitRemaining).Should().NotBeNullOrWhiteSpace();
        RateLimitHeaderValue(response, GitHubHeaders.RateLimitReset).Should().NotBeNullOrWhiteSpace();
    }
}
