using Core.Config;
using Core.Helpers.GitHub;

namespace Ui.Helpers;

public class UiSandboxCleanupHelper : GitHubCleanupHelper
{
    protected override string RepoFullName => TestConfig.UiTestRepo;

    protected override string? GitHubAuthToken => TestConfig.UiApiToken;
}
