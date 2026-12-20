namespace Ui.Helpers;

internal static class GitHubStateLabels
{
    // Visible GitHub state labels (tab names, status badges) — not the lowercase
    // wire values, which live in GitHubEndpoints.StateOpen/StateClosed
    internal const string Open = "Open";
    internal const string Closed = "Closed";

    // Issue status badge only: GitHub's issue statuses renamed the closed badge to "Done"
    // (state=CLOSED, stateReason=COMPLETED, status.name=Done — observed 2026-12-20). The
    // list tabs and the pull-request badges still read "Closed".
    internal const string Done = "Done";
}
