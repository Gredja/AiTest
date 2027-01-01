using Core.Config;
using Microsoft.Playwright;

namespace Ui.Wikimedia.Pages;

internal sealed class WikidataMainPage(IPage page)
{
    internal async Task GotoMainPageAsync()
    {
        await page.GotoAsync(WikimediaUiEndpoints.WikidataMainPage);
        await MainHeading.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible
        });
    }

    internal async Task GotoQ6ItemAsync(string expectedHeadingName)
    {
        await page.GotoAsync(WikimediaUiEndpoints.WikidataQ6Item);
        await ItemHeading(expectedHeadingName).WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible
        });
    }

    internal Task<bool> IsMainHeadingVisibleAsync() => MainHeading.IsVisibleAsync();

    internal Task<bool> IsSearchBoxVisibleAsync() => SearchBox.IsVisibleAsync();

    internal Task<bool> IsStatementsHeadingVisibleAsync() => StatementsHeading.IsVisibleAsync();

    // Live-dump 2026-12-31 (locator-dump, anonymous Main_Page):
    // [heading] "Main Page" (level=1); [searchbox] "Search Wikidata";
    // live-dump 2026-12-31 (Q6 item page):
    // [heading] "Wikipedia:What we do on this wiki (Q6)" (level=1) — label + Q-id identity;
    // [heading] "Statements" (level=2) — item body root
    private ILocator MainHeading =>
        page.GetByRole(AriaRole.Heading, new PageGetByRoleOptions
        {
            Name = "Main Page",
            Level = 1
        });

    private ILocator SearchBox => page.GetByRole(AriaRole.Searchbox);

    private ILocator StatementsHeading =>
        page.GetByRole(AriaRole.Heading, new PageGetByRoleOptions
        {
            Name = "Statements",
            Level = 2
        });

    private ILocator ItemHeading(string expectedName) =>
        page.GetByRole(AriaRole.Heading, new PageGetByRoleOptions
        {
            Name = expectedName,
            Level = 1
        });
}
