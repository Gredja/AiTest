using Core.Config;
using Core.Logging;
using Microsoft.Playwright;
using NUnit.Framework.Interfaces;
using Ui.Helpers;

namespace Ui.Wikimedia.Tests.Support;

public abstract class WikimediaTestBase
{
    private const string WikimediaArtifactsDirectory = "wikimedia-artifacts";
    internal const int UiTimeoutMs = Ui.Helpers.UiTimeout.UiTimeoutMs;

    private IPlaywright? _playwright;
    private IBrowser? _browser;
    private IBrowserContext? _context;
    private IPage? _page;
    private WikimediaBrowser? _browserWrapper;

    internal WikimediaBrowser Browser => _browserWrapper
        ?? throw new InvalidOperationException("Browser wrapper not initialized — OpenContextAsync has not run");

    [OneTimeSetUp]
    public async Task LaunchBrowserAsync()
    {
        _playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        _browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
        {
            Headless = TestConfig.IsUiHeadless
        });
    }

    // The test instances carry no per-user state — every context is anonymous by design
    [SetUp]
    public async Task OpenContextAsync()
    {
        _context = await _browser!.NewContextAsync(new BrowserNewContextOptions
        {
            ViewportSize = new ViewportSize { Width = UiViewport.Width, Height = UiViewport.Height }
        });
        await _context.Tracing.StartAsync(new TracingStartOptions
        {
            Screenshots = true,
            Snapshots = true
        });

        _page = await _context.NewPageAsync();
        await _page.BringToFrontAsync();
        _page.SetDefaultTimeout(UiTimeoutMs);
        _page.SetDefaultNavigationTimeout(UiTimeoutMs);
        _browserWrapper = new WikimediaBrowser(_page);
    }

    [TearDown]
    public async Task CloseContextAsync()
    {
        if (_context is null)
        {
            return;
        }

        var isFailed = TestContext.CurrentContext.Result.Outcome.Status == TestStatus.Failed;

        if (isFailed)
        {
            await CaptureFailureScreenshotAsync();
        }

        await StopTracingAsync(isFailed);

        await _context.CloseAsync();
        _context = null;
        _page = null;
        _browserWrapper = null;
    }

    private async Task CaptureFailureScreenshotAsync()
    {
        var artifacts = ResolveArtifactsDirectory();
        var failedName = ArtifactNamingHelper.SanitizeFileName(TestContext.CurrentContext.Test.Name);
        await _page!.ScreenshotAsync(new PageScreenshotOptions
        {
            Path = Path.Combine(artifacts, $"{failedName}.png"),
            FullPage = true
        });
    }

    private async Task StopTracingAsync(bool isFailed)
    {
        if (isFailed)
        {
            var traceName = ArtifactNamingHelper.SanitizeFileName(TestContext.CurrentContext.Test.Name);
            await _context!.Tracing.StopAsync(new TracingStopOptions
            {
                Path = Path.Combine(ResolveArtifactsDirectory(), $"{traceName}.zip")
            });
        }
        else
        {
            await _context!.Tracing.StopAsync();
        }
    }

    private static string ResolveArtifactsDirectory()
    {
        var directory = Path.Combine(TestRunWorkspace.Resolve(), WikimediaArtifactsDirectory);
        Directory.CreateDirectory(directory);

        return directory;
    }

    [OneTimeTearDown]
    public async Task CloseBrowserAsync()
    {
        if (_browser is not null)
        {
            await _browser.CloseAsync();
        }

        _playwright?.Dispose();
    }
}
