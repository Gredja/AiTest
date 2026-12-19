using Core.Models.GitHub;
using Core.Config;
using Core.Helpers;
using System.Globalization;
using System.Net;
using FluentAssertions;
using static Core.Helpers.TestDataConstants;
using E2E.GitHub.Tests.Support;

namespace E2E.GitHub.Tests;

[TestFixture]
[AllureNUnit]
[Category("GitHubE2E")]
public class RateLimitDrainTests : GitHubE2ETestBase
{
    private const int DrainCallCount = 5;
    private const int QuotaHeadroom = 10;
    private const int AuthenticatedRateLimit = 5000;
    private const int MaxProbeAttempts = 2;

    [Test]
    [Category("Regression")]
    [Description("E2E-6 Rate limit drain: consume calls → verify remaining decrements → verify reset is future")]
    public async Task RateLimitDrain_Consume_VerifyDecrement_VerifyReset()
    {
        var remainingFirst = 0;
        var remainingLast = 0;
        var resetTime = DateTimeOffset.MinValue;

        for (var attempt = 0; attempt < MaxProbeAttempts; attempt++)
        {
            var first = await Get<RepositoryModelResponse>(GitHubEndpoints.ReposById, TestRepoParam());
            first.ShouldHaveStatusCode(HttpStatusCode.OK);

            var limitHeader = RateLimitHeaderValue(first, GitHubHeaders.RateLimitLimit);
            limitHeader.Should().NotBeNullOrWhiteSpace("counting response must carry the rate limit header");
            var limit = int.Parse(limitHeader, CultureInfo.InvariantCulture);
            limit.Should().BeGreaterThan(0, "rate limit ceiling must be declared");
            if (limit != AuthenticatedRateLimit)
            {
                TestContext.WriteLine(
                    $"soft-check: primary quota {limit} differs from the documented {AuthenticatedRateLimit} (OB §16) — GitHub policy change?");
            }

            var remainingHeader = RateLimitHeaderValue(first, GitHubHeaders.RateLimitRemaining);
            remainingHeader.Should().NotBeNullOrWhiteSpace(RateLimitRemainingHeaderMessage);
            remainingFirst = int.Parse(remainingHeader, CultureInfo.InvariantCulture);
            if (remainingFirst <= DrainCallCount + QuotaHeadroom)
            {
                AssertHelper.MarkInconclusive(
                    $"rate-limit headroom {remainingFirst} ≤ {DrainCallCount + QuotaHeadroom} — wait for the hourly reset; informational, no drain calls consumed");
            }

            var last = first;
            for (var call = 1; call < DrainCallCount; call++)
            {
                last = await Get<RepositoryModelResponse>(GitHubEndpoints.ReposById, TestRepoParam());
                last.ShouldHaveStatusCode(HttpStatusCode.OK);
            }

            var remainingLastHeader = RateLimitHeaderValue(last, GitHubHeaders.RateLimitRemaining);
            remainingLastHeader.Should().NotBeNullOrWhiteSpace(RateLimitRemainingHeaderMessage);
            remainingLast = int.Parse(remainingLastHeader, CultureInfo.InvariantCulture);

            var resetHeader = RateLimitHeaderValue(first, GitHubHeaders.RateLimitReset);
            resetHeader.Should().NotBeNullOrWhiteSpace("counting response must carry the reset timestamp");
            resetTime = DateTimeOffset.FromUnixTimeSeconds(long.Parse(resetHeader, CultureInfo.InvariantCulture));

            if (remainingLast < remainingFirst)
            {
                break;
            }
        }

        remainingLast.Should().BeLessThan(remainingFirst,
            "every counting API call must decrement the remaining quota");
        (remainingFirst - remainingLast).Should().BeGreaterThanOrEqualTo(DrainCallCount - 1,
            "each of this test's drain calls must be accounted in the headers");
        // skew margin: a fast local clock must not fail a correct server reset value
        resetTime.Should().BeAfter(DateTimeOffset.UtcNow.AddMinutes(-1), "reset must schedule the next quota window");
    }
}
