using Microsoft.Playwright;
using Ui.Wikimedia.Pages;

namespace Ui.Wikimedia.Tests.Support;

internal sealed class WikimediaBrowser
{
    internal WikimediaBrowser(IPage page)
    {
        Page = page;
        Wikipedia = new WikipediaMainPage(page);
        Wikidata = new WikidataMainPage(page);
    }

    internal IPage Page { get; }
    internal WikipediaMainPage Wikipedia { get; }
    internal WikidataMainPage Wikidata { get; }
}
