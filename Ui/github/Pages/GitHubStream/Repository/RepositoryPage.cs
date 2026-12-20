using Core.Config;
using Microsoft.Playwright;
using Ui.Helpers;

namespace Ui.Github.Pages.GitHubStream.Repository;

internal sealed class RepositoryPage(IPage page) : RepositoryPageBase(page)
{
    internal async Task OpenAsync() => await _page.GotoAsync($"{GitHubUiEndpoints.BaseUrl}{GitHubUiEndpoints.RepoPath}");

    internal async Task<string> GetDefaultBranchAsync() =>
        (await _branchButton.TextContentAsync())?.Trim() ?? string.Empty;

    internal async Task<int> GetDescriptionOccurrencesAsync(string description) =>
        await _page.GetByText(description).CountAsync();

    internal async Task NavigateToIssuesAsync()
    {
        await _issuesTabLink.ClickAsync();
        await _page.WaitForURLAsync(url => url.Contains(GitHubUiEndpoints.IssuesFragment));

        // the URL flips before the list paints (Turbo swap) — waiting only for the URL lets the
        // caller assert on the previous paint (observed 2026-12-20: the heading check ran on the
        // repo root). Wait for the element that exists only after the outcome; same pattern as
        // IssuesPage._issuesHeading, reused per Rules/ui-testing.md → Locators (reuse before extract).
        await _issuesListHeading.WaitForAsync();
    }

    private readonly ILocator _branchButton = page.GetByRole(AriaRole.Button, new() { Name = "main branch" });
    private readonly ILocator _issuesTabLink = page.GetByRole(AriaRole.Link, new() { Name = GitHubUiLabels.Issues, Exact = true });
    private readonly ILocator _issuesListHeading =
        page.GetByRole(AriaRole.Heading, new() { Name = GitHubUiLabels.Issues, Level = 1 });
}
