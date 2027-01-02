using System.Diagnostics;
using Core.Helpers;
using FluentAssertions;

namespace Api.CoreHelpers;

[TestFixture]
[AllureNUnit]
[Category("Core")]
public class WaitHelperTests
{
    private static readonly TimeSpan PacedWaitTimeout = TimeSpan.FromMilliseconds(1000);
    private static readonly TimeSpan PacedWaitInterval = TimeSpan.FromMilliseconds(700);
    private static readonly TimeSpan PacedWaitFlipDelay = TimeSpan.FromMilliseconds(1500);
    private static readonly TimeSpan PacedWaitMaximumElapsed = TimeSpan.FromMilliseconds(1150);
    private const int ZeroTimeoutIterations = 1_000_000;
    private const int ZeroTimeoutAttemptCeiling = 250;
    private const int NeverMetAttemptCeiling = 100;
    private const int PacedWaitMinimumAttempts = 3;

    [Test]
    [Description("Condition met on the first attempt returns immediately with attempt count 1")]
    [Category("Regression")]
    public async Task WaitUntilAsync_ConditionMetOnFirstAttempt_ReturnsSuccess()
    {
        var actionCalls = 0;

        var result = await WaitHelper.WaitUntilAsync(
            () =>
            {
                actionCalls++;
                return Task.FromResult(42);
            },
            value => value == 42);

        result.IsSuccess.Should().BeTrue();
        result.Attempts.Should().Be(1);
        result.LastValue.Should().Be(42);
        actionCalls.Should().Be(1);
    }

    [Test]
    [Description("Default interval paces retries: a false first attempt waits ~2s before succeeding")]
    [Category("Regression")]
    public async Task WaitUntilAsync_DefaultIntervalUsedBetweenAttempts_RetriesAfterDefaultDelay()
    {
        var actionCalls = 0;

        var result = await WaitHelper.WaitUntilAsync(
            () =>
            {
                actionCalls++;
                return Task.FromResult(actionCalls);
            },
            value => value >= 2);

        result.IsSuccess.Should().BeTrue();
        result.Attempts.Should().Be(2);
        result.Elapsed.Should().BeGreaterThanOrEqualTo(
            TimeSpan.FromSeconds(1),
            "the default interval between attempts is 2 seconds");
    }

    [Test]
    [Description("Condition met after an explicit short-interval retry returns success with attempts = 2")]
    [Category("Regression")]
    public async Task WaitUntilAsync_ConditionMetAfterRetry_ReturnsSuccess()
    {
        var actionCalls = 0;

        var result = await WaitHelper.WaitUntilAsync(
            () =>
            {
                actionCalls++;
                return Task.FromResult(actionCalls);
            },
            value => value >= 2,
            timeout: TimeSpan.FromSeconds(5),
            interval: TimeSpan.FromMilliseconds(10));

        result.IsSuccess.Should().BeTrue();
        result.Attempts.Should().Be(2);
    }

    [Test]
    [Description("Condition never met exhausts the timeout and returns failure with the last value")]
    [Category("Regression")]
    public async Task WaitUntilAsync_ConditionNeverMet_TimesOutWithFailure()
    {
        var callAttempts = 0;

        var result = await WaitHelper.WaitUntilAsync(
            () => Task.FromResult(-1),
            value => value > 0 || ++callAttempts >= NeverMetAttemptCeiling,
            timeout: TimeSpan.FromMilliseconds(50),
            interval: TimeSpan.FromMilliseconds(10));

        result.IsSuccess.Should().BeFalse();
        result.LastValue.Should().Be(-1);
        result.Attempts.Should().BeGreaterThanOrEqualTo(2);
    }

    [Test]
    [Description("Cancellation aborts the wait while the action is still in flight")]
    [Category("Regression")]
    public async Task WaitUntilAsync_CancelledWhileActionInFlight_ThrowsOperationCanceled()
    {
        using var cancellation = new CancellationTokenSource();
        var neverCompletes = new TaskCompletionSource<int>();

        var waitTask = WaitHelper.WaitUntilAsync(
            () => neverCompletes.Task,
            value => value > 0,
            cancellationToken: cancellation.Token);

        await Task.Delay(50);
        waitTask.IsCompleted.Should().BeFalse("the wait must still be blocked on the in-flight action");
        cancellation.Cancel();

        var act = async () => await waitTask;

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Test]
    [Description("A zero timeout ends every wait on the first attempt")]
    [Category("Regression")]
    public async Task WaitUntilAsync_ZeroTimeout_EndsOnFirstAttempt()
    {
        var cachedValue = Task.FromResult(-1);

        for (var iteration = 0; iteration < ZeroTimeoutIterations; iteration++)
        {
            var callAttempts = 0;
            var result = await WaitHelper.WaitUntilAsync(
                () => cachedValue,
                value => value > 0 || ++callAttempts >= ZeroTimeoutAttemptCeiling,
                timeout: TimeSpan.Zero,
                interval: TimeSpan.FromMilliseconds(1));

            result.IsSuccess.Should().BeFalse();
            result.Attempts.Should().Be(1, "a zero timeout must not retry");
        }
    }

    [Test]
    [Description("An explicit timeout and interval pace the wait: failure lands on the timeout with attempts from the interval")]
    [Category("Regression")]
    public async Task WaitUntilAsync_CustomTimeoutAndInterval_RespectsBoth()
    {
        var flip = Stopwatch.StartNew();

        var result = await WaitHelper.WaitUntilAsync(
            () => Task.FromResult(-1),
            value => value > 0 || flip.Elapsed >= PacedWaitFlipDelay,
            timeout: PacedWaitTimeout,
            interval: PacedWaitInterval);

        result.IsSuccess.Should().BeFalse();
        result.Attempts.Should().BeGreaterThanOrEqualTo(
            PacedWaitMinimumAttempts,
            "the interval must pace retries inside the timeout");
        result.Elapsed.Should().BeLessThan(
            PacedWaitMaximumElapsed,
            "the wait must end at the timeout, not after extra full intervals");
    }
}
