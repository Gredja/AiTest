using Core.Config;
using FluentAssertions;
using Ui.Wikimedia.Tests.Support;

namespace Ui.Wikimedia.Tests;

[TestFixture]
[AllureNUnit]
[Category("WikidataUi")]
public class WikidataMainPageUiTests : WikimediaTestBase
{
    [Test]
    [Category("Smoke")]
    [Description("UI-4 Main_Page renders the Main Page heading and search box (live-dump 2026-12-31)")]
    public async Task Main_Page_ShowsHeadingAndSearchBox()
    {
        await Browser.Wikidata.GotoMainPageAsync();

        (await Browser.Wikidata.IsMainHeadingVisibleAsync())
            .Should().BeTrue("the anonymous Main_Page must render its heading");
        (await Browser.Wikidata.IsSearchBoxVisibleAsync())
            .Should().BeTrue("the anonymous Main_Page must expose the site search box");
    }

    [Test]
    [Category("Smoke")]
    [Description("UI-5 Q6 item page shows the English label with Q-id and the Statements root")]
    public async Task ItemPage_ShowsLabelWithId()
    {
        var expectedHeading =
            $"{WikimediaEndpoints.ExistingWikidataEntityEnglishLabel} ({WikimediaEndpoints.ExistingWikidataEntityId})";

        await Browser.Wikidata.GotoQ6ItemAsync(expectedHeading);

        (await Browser.Wikidata.IsStatementsHeadingVisibleAsync())
            .Should().BeTrue("the item body must expose the Statements section");
    }
}
