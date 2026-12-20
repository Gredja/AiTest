using Core.Logging;
using static AllureAdapter.Helpers.AllureConstants;

namespace AllureAdapter.Helpers;

internal static class AllureTestResultBuilderHelper
{
    internal static Dictionary<string, object> BuildTestResult(TestResultParams resultParams)
    {
        var result = CreateBaseResult(resultParams);

        if (resultParams.StatusMessage is not null)
        {
            result["statusDetails"] = BuildStatusDetails(resultParams.StatusMessage, resultParams.StatusTrace);
        }

        if (resultParams.Description is not null)
        {
            result["description"] = resultParams.Description;
        }

        return result;
    }

    internal static Dictionary<string, object> BuildContainer(string uuid, string name, List<string> children) =>
        new Dictionary<string, object>
        {
            [UuidKey] = uuid,
            [IdKey] = name,
            [NameKey] = name,
            ["children"] = children,
            [TimeKey] = new Dictionary<string, long> { [StartKey] = 0, [StopKey] = 0, [DurationKey] = 0 },
            [LabelsKey] = new List<Dictionary<string, string>>
            {
                new() { [NameKey] = AllureConstants.LabelSuite, [ValueKey] = name }
            }
        };

    private static Dictionary<string, object> CreateBaseResult(TestResultParams resultParams) =>
        new Dictionary<string, object>
        {
            [UuidKey] = resultParams.Uuid,
            ["testCaseId"] = resultParams.FullName,
            [IdKey] = resultParams.FullName,
            [NameKey] = resultParams.Name,
            ["fullName"] = resultParams.FullName,
            [TimeKey] = BuildTime(resultParams.StartMilliseconds, resultParams.StopMilliseconds),
            ["status"] = resultParams.Status,
            [LabelsKey] = BuildLabels(resultParams),
            ["links"] = new List<object>(),
            ["steps"] = new List<object>(),
            ["attachments"] = new List<object>()
        };

    private static Dictionary<string, long> BuildTime(long startMilliseconds, long stopMilliseconds) =>
        new Dictionary<string, long>
        {
            [StartKey] = startMilliseconds,
            [StopKey] = stopMilliseconds,
            [DurationKey] = stopMilliseconds - startMilliseconds
        };

    // statusDetails ship in allure-results, which nightly uploads as a CI artifact —
    // mask secrets and addresses at the source (playbook §5.7), same pass as the run report
    private static Dictionary<string, string> BuildStatusDetails(string message, string? trace) =>
        new Dictionary<string, string>
        {
            ["message"] = CredentialRedactor.RedactPii(CredentialRedactor.Redact(message)),
            ["trace"] = CredentialRedactor.RedactPii(CredentialRedactor.Redact(trace ?? string.Empty))
        };

    private static List<Dictionary<string, string>> BuildLabels(TestResultParams resultParams)
    {
        var serviceName = ExtractServiceName(resultParams.TestClassName);

        var labels = new List<Dictionary<string, string>>
        {
            new() { [NameKey] = "framework", [ValueKey] = "nunit" },
            new() { [NameKey] = "host", [ValueKey] = Environment.MachineName },
            new() { [NameKey] = "package", [ValueKey] = resultParams.TestClassName ?? "Tests" },
            new() { [NameKey] = "parentSuite", [ValueKey] = serviceName },
            new() { [NameKey] = AllureConstants.LabelSuite, [ValueKey] = resultParams.TestClassName ?? "Tests" }
        };

        AddOptionalLabels(labels, resultParams);

        return labels;
    }

    private static void AddOptionalLabels(List<Dictionary<string, string>> labels, TestResultParams resultParams) =>
        resultParams.Categories?.ForEach(category =>
            labels.Add(new() { [NameKey] = "tag", [ValueKey] = category }));

    private static string ExtractServiceName(string? testClassName)
    {
        if (string.IsNullOrEmpty(testClassName))
        {
            return "Tests";
        }

        var parts = testClassName.Split('.');

        for (var i = 0; i < parts.Length; i++)
        {
            if (parts[i] == "Tests" && i > 0)
            {
                return parts[i - 1];
            }
        }

        return parts.Length > 1 ? parts[1] : "Tests";
    }
}
