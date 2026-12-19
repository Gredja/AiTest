using Core.Config;
using Core.Helpers;
using Microsoft.Playwright;
using Ui.Helpers;

namespace Ui.Github.Pages.Common;

internal sealed class LoginPage(IPage page)
{
    internal async Task OpenAsync() => await page.GotoAsync($"{GitHubUiEndpoints.BaseUrl}{GitHubUiEndpoints.LoginPath}");

    internal async Task SignInAsync(string login, string password)
    {
        await _usernameTextbox.FillAsync(login);
        await _passwordTextbox.FillAsync(password);
        await _signInButton.ClickAsync();
        await page.WaitForURLAsync(url => !url.Contains(GitHubUiEndpoints.LoginPath));
    }

    internal async Task<WaitResult<bool>> WaitForLoginRedirectAsync() =>
        await WaitHelper.WaitUntilAsync(
            async () => page.Url.Contains(GitHubUiEndpoints.LoginPath) && await _signInHeading.CountAsync() > 0,
            isLogin => isLogin);

    internal async Task<bool> HasSignInLinkAsync() =>
        await _signInLink.CountAsync() > 0;

    private readonly ILocator _usernameTextbox = page.GetByRole(AriaRole.Textbox, new() { Name = "Username or email address" });
    private readonly ILocator _passwordTextbox = page.GetByRole(AriaRole.Textbox, new() { Name = "Password" });
    private readonly ILocator _signInButton = page.GetByRole(AriaRole.Button, new() { Name = GitHubUiLabels.SignIn, Exact = true });
    private readonly ILocator _signInHeading = page.GetByRole(AriaRole.Heading, new() { Name = "Sign in to GitHub" });
    private readonly ILocator _signInLink = page.GetByRole(AriaRole.Link, new() { Name = GitHubUiLabels.SignIn, Exact = true });
}
