using System.Globalization;
using System.Net;
using NUnit.Framework;
using RestSharp;

namespace Core.Helpers;

public class WikimediaRequestHelper : RequestHelper
{
    // WMF edge throttles bursts from one IP (observed 429 on consecutive test runs) —
    // pace fixtures test-by-test; the 429 backoff below stays as the safety net
    private const int InterTestDelayMs = 2000;

    private static readonly int[] RateLimitBackoffMs = [5000, 15000, 30000, 60000];

    // Test seam: offline Category=Core tests replace the delay with a no-op and record
    // the requested values (mutation-sensitive per Rules/test-practices.md)
    protected virtual Task WaitForDelayAsync(int delayMs) => Task.Delay(delayMs);

    [SetUp]
    public Task PaceBeforeTestAsync() => WaitForDelayAsync(InterTestDelayMs);

    public new async Task<RestResponse<T>> Get<T>(
        string endpoint,
        List<RequestDictionaryModel>? additionalParams = null)
    {
        for (var attempt = 0; ; attempt++)
        {
            var response = await base.Get<T>(endpoint, additionalParams);
            if (!IsRateLimited(response) || attempt >= RateLimitBackoffMs.Length)
            {
                return response;
            }

            await WaitForDelayAsync(RateLimitBackoffMs[attempt]);
        }
    }

    protected async Task<RestResponse<T>> PostForm<T>(
        string endpoint,
        List<RequestDictionaryModel> formFields)
    {
        for (var attempt = 0; ; attempt++)
        {
            var response = await ExecutePostForm<T>(endpoint, formFields);
            if (!IsRateLimited(response) || attempt >= RateLimitBackoffMs.Length)
            {
                return response;
            }

            await WaitForDelayAsync(RateLimitBackoffMs[attempt]);
        }
    }

    private static bool IsRateLimited(RestResponse response) =>
        response.StatusCode == HttpStatusCode.TooManyRequests;

    private async Task<RestResponse<T>> ExecutePostForm<T>(
        string endpoint,
        List<RequestDictionaryModel> formFields)
    {
        var request = new RestRequest(endpoint, Method.Post);

        foreach (var field in formFields)
        {
            request.AddParameter(
                field.Key,
                Convert.ToString(field.Value, CultureInfo.InvariantCulture));
        }

        return await Client.ExecuteAsync<T>(request);
    }
}