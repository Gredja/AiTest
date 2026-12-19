namespace Ui.Helpers;

// Single source for the viewport both UI suites launch their browser at — defined once so
// the GitHub and MoodleDemo fixtures can never drift apart (Rules/ui-testing.md → Structure)
public static class UiViewport
{
    public const int Width = 1440;
    public const int Height = 900;
}
