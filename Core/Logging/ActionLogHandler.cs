using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace Core.Logging;

internal sealed class ActionLogHandler : DelegatingHandler
{
    private const int MaxLoggedBodyBytes = 4096;

    // Query-string credential names that must never reach the log file as-is
    private static readonly Regex _sensitiveQueryPattern = new(
        @"([?&](?:access_token|private_token|token|client_secret|password|secret)=)[^&#]*",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // Token shapes that must never leave the machine: PATs and Authorization header values
    private static readonly Regex _sensitiveTokenPattern = new(
        @"\b(?:ghp|gho|ghu|ghs|ghr)_[A-Za-z0-9]+|github_pat_[A-Za-z0-9_]+|Bearer\s+\S+",
        RegexOptions.Compiled);

    public ActionLogHandler(HttpMessageHandler innerHandler) : base(innerHandler)
    {
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        var requestBody = await BufferRequestAsync(request, cancellationToken);
        var response = await base.SendAsync(request, cancellationToken);
        var responseBody = await BufferResponseAsync(response, cancellationToken);
        stopwatch.Stop();

        // Invariant: never log headers — the Authorization Bearer (PAT) lives there;
        // query-string credentials and token shapes are masked by Redact instead
        ActionLogger.Logger.Information(
            "{Method} {Url} -> {StatusCode} in {DurationMs} ms | {RequestBody} | {ResponseBody}",
            request.Method.Method,
            Redact(request.RequestUri?.ToString() ?? string.Empty),
            (int)response.StatusCode,
            (int)stopwatch.Elapsed.TotalMilliseconds,
            Escape(Redact(requestBody)),
            Escape(Redact(responseBody)));

        return response;
    }

    private static async Task<string> BufferRequestAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Content is null)
        {
            return string.Empty;
        }

        var buffered = await BufferAsync(request.Content, cancellationToken);
        request.Content = buffered;

        return await ReadForLogAsync(buffered, cancellationToken);
    }

    private static async Task<string> BufferResponseAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.Content is null)
        {
            return string.Empty;
        }

        var buffered = await BufferAsync(response.Content, cancellationToken);
        response.Content = buffered;

        return await ReadForLogAsync(buffered, cancellationToken);
    }

    private static async Task<HttpContent> BufferAsync(HttpContent content, CancellationToken cancellationToken)
    {
        var bytes = await content.ReadAsByteArrayAsync(cancellationToken);
        var buffered = new ByteArrayContent(bytes);

        foreach (var header in content.Headers)
        {
            buffered.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }

        return buffered;
    }

    // The full body must stay buffered for the caller, but decoding it whole would double
    // memory and add latency to every request — decode only a bounded prefix for the log line
    private static async Task<string> ReadForLogAsync(HttpContent content, CancellationToken cancellationToken)
    {
        var bytes = await content.ReadAsByteArrayAsync(cancellationToken);
        if (bytes.Length <= MaxLoggedBodyBytes)
        {
            return Encoding.UTF8.GetString(bytes);
        }

        return $"{Encoding.UTF8.GetString(bytes, 0, MaxLoggedBodyBytes)}...[truncated, total {bytes.Length} bytes]";
    }

    private const string RawCrlf = "\r\n";
    private const string RawCarriageReturn = "\r";
    private const string RawLineFeed = "\n";
    private const string EscapedNewline = "\\n";
    private const string RedactionReplacement = "$1***";
    private const string TokenReplacement = "<redacted>";

    private static string Escape(string value) =>
        value.Replace(RawCrlf, EscapedNewline).Replace(RawCarriageReturn, EscapedNewline).Replace(RawLineFeed, EscapedNewline);

    // Shared by every egress point (action log, run report) so a secret cannot leave the
    // machine through whichever writer happens to run last — Rules/git.md → Secrets.
    internal static string Redact(string value) =>
        _sensitiveTokenPattern.Replace(_sensitiveQueryPattern.Replace(value, RedactionReplacement), TokenReplacement);
}
