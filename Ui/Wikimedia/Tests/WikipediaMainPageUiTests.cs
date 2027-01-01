using FluentAssertions;
using Ui.Wikimedia.Tests.Support;

namespace Ui.Wikimedia.Tests;

[TestFixture]
[AllureNUnit]
[Category("WikipediaUi")]
public class WikipediaMainPageUiTests : WikimediaTestBase
{
    [Test]
    [Category("Smoke")]
    [Description("UI-1 Main_Page renders content heading and search box (live-dump 2026-12-31)")]
    public async Task Main_Page_ShowsContentHeadingAndSearchBox()
    {
        await Browser.Wikipedia.GotoMainPageAsync();

        (await Browser.Wikipedia.IsContentHeadingVisibleAsync())
            .Should().BeTrue("the Main_Page must render its content heading");
        (await Browser.Wikipedia.IsSearchBoxVisibleAsync())
            .Should().BeTrue("the anonymous Main_Page must expose the site search box");
    }

    [Test]
    [Category("Smoke")]
    [Description("UI-2 Fulltext search navigation lands on the Search results heading")]
    public async Task Search_NavigationShowsResultsHeading()
    {
        await Browser.Wikipedia.GotoSearchResultsAsync("test");

        (await Browser.Wikipedia.IsSearchResultsHeadingVisibleAsync())
            .Should().BeTrue("the fulltext search URL must render the results page");
    }

    [Test]
    [Category("Smoke")]
    [Description("UI-3 Main_Page exposes the logged-out entry point (Log in)")]
    public async Task Main_Page_ShowsLoggedOutEntryPoints()
    {
        await Browser.Wikipedia.GotoMainPageAsync();

        (await Browser.Wikipedia.IsLoginLinkVisibleAsync())
            .Should().BeTrue("an anonymous visitor must see the log-in entry point");
    }
}
