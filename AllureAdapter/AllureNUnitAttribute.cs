using AllureAdapter.Helpers;
using NUnit.Framework;
using NUnit.Framework.Interfaces;
using NUnit.Framework.Internal;
using System.Collections.Concurrent;

namespace AllureAdapter;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public class AllureNUnitAttribute : Attribute, ITestAction
{
    private static readonly string _resultsDir = AllureHelper.GetResultsDirectory();
    private static readonly ConcurrentDictionary<string, ContainerInfo> _containers = new();

    // One attribute instance serves every test — parallel tests must not share state
    private static readonly AsyncLocal<long> _startTicks = new();
    private static readonly AsyncLocal<string> _testUuid = new();

    public void BeforeTest(ITest test)
    {
        _startTicks.Value = Environment.TickCount64;
        _testUuid.Value = Guid.NewGuid().ToString();
    }

    public void AfterTest(ITest test) =>
        WriteTestResult(test, _testUuid.Value ?? string.Empty, _startTicks.Value);

    public ActionTargets Targets => ActionTargets.Test;

    private static void WriteTestResult(ITest test, string uuid, long startTicks)
    {
        var elapsed = Environment.TickCount64 - startTicks;
        var result = TestContext.CurrentContext.Result;
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        var status = MapTestStatus(result.Outcome.Status);
        var description = GetDescription(test);

        var testResult = AllureTestResultBuilderHelper.BuildTestResult(new TestResultParams(
            Uuid: uuid,
            FullName: test.FullName,
            Name: test.Name,
            StartMilliseconds: now - elapsed,
            StopMilliseconds: now,
            Status: status,
            StatusMessage: status == AllureConstants.StatusFailed ? result.Message : null,
            StatusTrace: status == AllureConstants.StatusFailed ? result.StackTrace : null,
            Description: description,
            TestClassName: test.ClassName,
            Categories: GetCategories(test)));

        AllureJsonWriterHelper.WriteResultFile(_resultsDir, testResult);
        AddToContainer(test, uuid);
    }

    private static string MapTestStatus(TestStatus outcome) => outcome switch
    {
        TestStatus.Passed => AllureConstants.StatusPassed,
        TestStatus.Failed => AllureConstants.StatusFailed,
        TestStatus.Skipped => AllureConstants.StatusSkipped,
        _ => AllureConstants.StatusBroken
    };

    private static void AddToContainer(ITest test, string uuid)
    {
        var containerUuid = EnsureContainer(test);
        if (!_containers.TryGetValue(containerUuid, out var containerInfo))
        {
            return;
        }

        lock (containerInfo.Sync)
        {
            if (containerInfo.Children.Contains(uuid))
            {
                return;
            }

            containerInfo.Children.Add(uuid);

            // snapshot and file write under the same lock — a parallel writer would
            // otherwise overwrite the container file from a stale snapshot and drop
            // the newer child uuid (I/O stays inside deliberately: correctness beats
            // the micro-critical-section; moving it out needs per-container versioning)
            var container = AllureTestResultBuilderHelper.BuildContainer(
                containerUuid, containerInfo.Name, containerInfo.Children.ToList());
            AllureJsonWriterHelper.WriteContainerFile(_resultsDir, containerUuid, container);
        }
    }

    private static string EnsureContainer(ITest test)
    {
        var className = test.ClassName ?? "Unknown";
        var containerUuid = GetDeterministicUuid(className);

        _containers.GetOrAdd(containerUuid, uuid => new ContainerInfo
        {
            Uuid = uuid,
            Name = className,
            Children = []
        });

        return containerUuid;
    }

    private const int GuidByteLength = 16;

    private static string GetDeterministicUuid(string input)
    {
        using var sha = System.Security.Cryptography.SHA256.Create();
        var hash = sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(input));

        return new Guid(hash[..GuidByteLength]).ToString();
    }

    private static List<string>? GetCategories(ITest test)
    {
        List<string> categories = [];

        // NUnit keeps fixture-level categories on the fixture test only — walk the parent chain
        for (var current = test; current is not null; current = current.Parent)
        {
            if (!current.Properties.ContainsKey(PropertyNames.Category))
            {
                continue;
            }

            categories.AddRange(current.Properties[PropertyNames.Category]
                .Cast<object>()
                .Select(value => value?.ToString() ?? string.Empty)
                .Where(value => !string.IsNullOrWhiteSpace(value)));
        }

        var distinct = categories.Distinct().ToList();

        return distinct.Count > 0 ? distinct : null;
    }

    private static string? GetDescription(ITest test)
    {
        if (test.Method?.MethodInfo is null)
        {
            return null;
        }

        return AllureHelper.GetDescription(test.Method.MethodInfo);
    }
}
