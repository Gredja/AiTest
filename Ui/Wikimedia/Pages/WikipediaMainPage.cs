using Core.Config;
using Microsoft.Playwright;

namespace Ui.Wikimedia.Pages;

internal sealed class WikipediaMainPage(IPage page)
{
    internal async Task GotoMainPageAsync()
    {
        await page.GotoAsync(WikimediaUiEndpoints.WikipediaMainPage);
        await ContentHeading.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible
        });
    }

    internal async Task GotoSearchResultsAsync(string term)
    {
        await page.GotoAsync(WikimediaUiEndpoints.WikipediaSearchResults(term));
        await SearchResultsHeading.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible
        });
    }

    internal Task<bool> IsSearchBoxVisibleAsync() => SearchBox.IsVisibleAsync();

    internal Task<bool> IsContentHeadingVisibleAsync() => ContentHeading.IsVisibleAsync();

    internal Task<bool> IsSearchResultsHeadingVisibleAsync() => SearchResultsHeading.IsVisibleAsync();

    internal Task<bool> IsLoginLinkVisibleAsync() => LoginLink.IsVisibleAsync();

    // Live-dump 2026-12-31 (locator-dump, anonymous Main_Page):
    // [searchbox] "Search Wikipedia" — the site search input;
    // [heading] "Please read before contributing here" (level=2) — first content heading;
    // [link] "Log in" — logged-out entry point;
    // live-dump 2026-12-31 (fulltext search URL):
    // [heading] "Search results" (level=1) — results page identity
    private ILocator SearchBox => page.GetByRole(AriaRole.Searchbox);

    private ILocator ContentHeading =>
        page.GetByRole(AriaRole.Heading).Filter(
            new LocatorFilterOptions { HasTextString = "Please read before contributing here" });

    private ILocator SearchResultsHeading =>
        page.GetByRole(AriaRole.Heading, new PageGetByRoleOptions
        {
            Name = "Search results",
            Level = 1
        });

    private ILocator LoginLink =>
        page.GetByRole(AriaRole.Link).Filter(new LocatorFilterOptions { HasTextString = "Log in" });
}
