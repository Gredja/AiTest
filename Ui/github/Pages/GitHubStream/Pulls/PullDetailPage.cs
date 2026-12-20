using Core.Config;
using Core.Helpers;
using Microsoft.Playwright;
using Ui.Helpers;

namespace Ui.Github.Pages.GitHubStream.Pulls;

internal sealed class PullDetailPage(IPage page)
{
    private static readonly TimeSpan _actionTimeout =
        TimeSpan.FromMilliseconds(UiTimeout.UiTimeoutMs);

    // must exceed the ~300ms render latency of GitHub controls, or the retry
    // re-applies before the previous effect lands
    private static readonly TimeSpan _actionRetryInterval = TimeSpan.FromMilliseconds(500);

    internal async Task OpenAsync(int pullNumber)
    {
        await page.GotoAsync($"{GitHubUiEndpoints.BaseUrl}{GitHubUiEndpoints.PullPath(pullNumber)}");
        await DismissOverviewPromoAsync();
    }

    // the promotional "new Overview page" dialog overlays the conversation and swallows
    // clicks in its area (observed 2026-11-12: EditBody could not open its options menu)
    internal async Task DismissOverviewPromoAsync()
    {
        if (await _overviewPromoDismissButton.CountAsync() > 0)
        {
            await _overviewPromoDismissButton.ClickAsync();
        }
    }

    internal async Task<bool> HasTitleAsync(string title) =>
        await _pullHeadings.Filter(new() { HasTextString = title }).CountAsync() > 0;

    private async Task<bool> HasBranchLinkAsync(string branchName) =>
        await _branchLinks.Filter(new() { HasTextString = branchName }).CountAsync() > 0;

    // pull-detail content hydrates after navigation — wait instead of an instant count
    internal async Task<WaitResult<bool>> WaitForTitleAsync(string title) =>
        await WaitHelper.WaitUntilAsync(() => HasTitleAsync(title), found => found);

    internal async Task<WaitResult<bool>> WaitForBranchLinkAsync(string branchName) =>
        await WaitHelper.WaitUntilAsync(() => HasBranchLinkAsync(branchName), found => found);

    internal async Task<bool> HasTextAsync(string text) =>
        await page.GetByText(text).CountAsync() > 0;

    internal async Task OpenFilesChangedAsync(int pullNumber) =>
        await page.GotoAsync($"{GitHubUiEndpoints.BaseUrl}{GitHubUiEndpoints.PullFilesPath(pullNumber)}");

    // the diff view hydrates after navigation — poll presence instead of an instant count
    internal async Task<WaitResult<bool>> WaitForFileAsync(string fileName) =>
        await WaitHelper.WaitUntilAsync(
            async () => await _fileTreeItems.Filter(new() { HasTextString = fileName }).CountAsync() > 0,
            isPresent => isPresent);

    internal async Task<bool> HasOpenStatusAsync() =>
        await _openStatusText.CountAsync() > 0;

    internal async Task<bool> HasClosedStatusAsync() =>
        await _closedStatusText.CountAsync() > 0;

    // the action click can be swallowed while the page hydrates (observed 2026-10-17:
    // close never reached the server) — re-apply until the outcome button appears
    internal async Task CloseAsync()
    {
        var closed = await RetryHelper.UntilAsync(
            async () => await _reopenPullButton.CountAsync() > 0,
            () => ClickOrReloadAsync(_closePullButton),
            _actionTimeout,
            _actionRetryInterval);

        if (!closed.IsSuccess)
        {
            throw new InvalidOperationException(
                $"reopen button never appeared after close (attempts={closed.Attempts}, elapsed={closed.Elapsed})");
        }

        await _closedStatusText.WaitForAsync();
    }

    internal async Task ReopenAsync()
    {
        var reopened = await RetryHelper.UntilAsync(
            async () => await _closePullButton.CountAsync() > 0,
            () => ClickOrReloadAsync(_reopenPullButton),
            _actionTimeout,
            _actionRetryInterval);

        if (!reopened.IsSuccess)
        {
            throw new InvalidOperationException(
                $"close button never appeared after reopen (attempts={reopened.Attempts}, elapsed={reopened.Elapsed})");
        }

        // the status badge re-renders after the button swap lands — wait for it too,
        // the test asserts on the badge, not the button
        await _openStatusText.WaitForAsync();
    }

    // no action button at all = the page is mid-rerender or served stale against the
    // API write → reload-poll; a disabled button means the previous click is still in
    // flight — clicking it would hang on actionability, so it is skipped
    private async Task ClickOrReloadAsync(ILocator actionButton)
    {
        if (await actionButton.CountAsync() == 0)
        {
            await page.ReloadAsync();

            return;
        }

        if (await actionButton.IsEnabledAsync())
        {
            await actionButton.ClickAsync();
        }
    }

    // the edit-title click can be swallowed while the page hydrates (observed 2026-10-19:
    // the editor never opened) — re-apply until the editor textbox shows up
    internal async Task BeginEditTitleAsync() =>
        await RetryHelper.UntilAsync(
            async () => await _editTitleTextbox.CountAsync() > 0,
            () => _editTitleButton.ClickAsync(),
            _actionTimeout,
            _actionRetryInterval);

    internal async Task SaveTitleAsync(string newTitle)
    {
        await _editTitleTextbox.FillAsync(newTitle);
        await _saveButtonText.ClickAsync();
        await _pullHeadings.Filter(new() { HasTextString = newTitle }).First.WaitForAsync();
    }

    internal async Task EditBodyAsync(string newBody)
    {
        await OpenCommentEditorAsync();

        await _commentBodyTextbox.FillAsync(newBody);
        await _updateCommentButton.ClickAsync();
        await page.GetByText(newBody).First.WaitForAsync();
    }

    // the options menu lazy-loads its items over HTTP — click the trigger only while the
    // menu is closed, click the item once it attached; an exhausted retry must fail here
    // with diagnostics, not burn the fill timeout downstream (observed 2026-11-12)
    private async Task OpenCommentEditorAsync()
    {
        var opened = await RetryHelper.UntilAsync(
            async () => await _commentBodyTextbox.CountAsync() > 0,
            async () =>
            {
                if (await _editCommentMenuItem.CountAsync() > 0)
                {
                    await _editCommentMenuItem.ClickAsync();
                }
                else
                {
                    await _descriptionOptionsButton.ClickAsync();
                }
            },
            _actionTimeout,
            _actionRetryInterval);

        if (!opened.IsSuccess)
        {
            throw new InvalidOperationException(
                $"comment editor did not open (attempts={opened.Attempts}, elapsed={opened.Elapsed})");
        }
    }

    // The confirm POST can return 200 while the client leaves the dialog open and the
    // badge stale (observed 2026-10-17: draft accepted server-side, UI unchanged) —
    // await the response, then poll the badge via reload; the server is the source of truth
    internal async Task<WaitResult<bool>> ConvertToDraftAsync()
    {
        var convertResponse = page.WaitForResponseAsync(response => response.Url.Contains(GitHubUiEndpoints.ConvertToDraftPathSegment));
        await _convertToDraftButton.ClickAsync();
        await _draftConfirmButton.ClickAsync();
        await convertResponse;

        return await RetryHelper.UntilAsync(
            async () => await _draftStatusText.CountAsync() > 0,
            () => page.ReloadAsync(),
            _actionTimeout);
    }

    // the editor hydrates after navigation — a fill before that lands the text visually
    // but leaves the submit disabled (observed 2026-10-17); re-fill until the button enables
    internal async Task AddCommentAsync(string body)
    {
        await RetryHelper.UntilAsync(
            async () => await _commentButton.IsEnabledAsync(),
            () => _commentTextbox.FillAsync(body),
            _actionTimeout,
            _actionRetryInterval);

        await _commentButton.ClickAsync();
        await page.GetByText(body).First.WaitForAsync();
    }

    private readonly ILocator _pullHeadings = page.GetByRole(AriaRole.Heading);
    private readonly ILocator _branchLinks = page.GetByRole(AriaRole.Link);
    private readonly ILocator _fileTreeItems = page.GetByRole(AriaRole.Treeitem);
    private readonly ILocator _openStatusText = page.GetByText(GitHubStateLabels.Open, new() { Exact = true }).First;
    private readonly ILocator _closedStatusText = page.GetByText(GitHubStateLabels.Closed, new() { Exact = true }).First;
    private readonly ILocator _draftStatusText = page.GetByText("Draft", new() { Exact = true }).First;
    private readonly ILocator _closePullButton = page.GetByRole(AriaRole.Button, new() { Name = "Close pull request" });
    private readonly ILocator _reopenPullButton = page.GetByRole(AriaRole.Button, new() { Name = "Reopen pull request" });
    private readonly ILocator _editTitleButton = page.GetByRole(AriaRole.Button, new() { Name = "Edit title" });
    private readonly ILocator _editTitleTextbox = page.GetByRole(AriaRole.Textbox, new() { Name = "Edit Pull Request Title" });
    private readonly ILocator _saveButtonText = page.GetByText(GitHubUiLabels.Save, new() { Exact = true });
    private readonly ILocator _descriptionOptionsButton = page.GetByRole(AriaRole.Button, new() { Name = "Show options" }).First;
    private readonly ILocator _editCommentMenuItem = page.GetByRole(AriaRole.Menuitem, new() { Name = "Edit comment" });
    private readonly ILocator _commentBodyTextbox = page.GetByRole(AriaRole.Textbox, new() { Name = "Comment body" });
    private readonly ILocator _updateCommentButton = page.GetByRole(AriaRole.Button, new() { Name = GitHubUiLabels.UpdateComment });
    // two triggers on the page carry this name (sidebar button + summary) — strict risk,
    // .First picks one deterministically; either opens a confirm dialog
    private readonly ILocator _convertToDraftButton = page.GetByRole(AriaRole.Button, new() { Name = GitHubUiLabels.ConvertToDraft }).First;

    // GitHub renders the confirm either as role=alertdialog (primer portal) or
    // role=dialog (details-overlay) — cover both
    private readonly ILocator _draftConfirmButton = page
        .GetByRole(AriaRole.Dialog)
        .Or(page.GetByRole(AriaRole.Alertdialog))
        .GetByRole(AriaRole.Button, new() { Name = GitHubUiLabels.ConvertToDraft });
    private readonly ILocator _commentTextbox = page.GetByRole(AriaRole.Textbox, new() { Name = GitHubUiLabels.Comment });
    private readonly ILocator _commentButton = page.GetByRole(AriaRole.Button, new() { Name = GitHubUiLabels.Comment, Exact = true });

    // Promo dialog overlays the page — dismiss it before interacting with PR controls
    private readonly ILocator _overviewPromoDismissButton = page.GetByRole(AriaRole.Button, new() { Name = "Not now" });
}
