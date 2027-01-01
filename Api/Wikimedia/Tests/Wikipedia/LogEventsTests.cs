using System.Net;
using Core.Config;
using Core.Helpers;
using Core.Models.Wikimedia;
using FluentAssertions;
using static Api.Wikimedia.Helpers.WikimediaParamHelper;

namespace Api.Wikimedia.Wikipedia;

[TestFixture]
[AllureNUnit]
[NonParallelizable]
[Category("Wikipedia")]
public class LogEventsTests : WikipediaRequestHelper
{
    [Test]
    [Category("HealthCheck")]
    [Description("21.1 Status code is 200 for list=logevents (OB §21)")]
    public async Task LogEvents_ReturnsOk()
    {
        var response = await Get<LogEventsModelResponse>(WikimediaEndpoints.Api, LogEventsParams());

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
    }

    [Test]
    [Category("Smoke")]
    [Description("21.2 Log events list is non-empty (OB §21)")]
    public async Task LogEvents_ReturnsNonEmptyList()
    {
        var response = await Get<LogEventsModelResponse>(WikimediaEndpoints.Api, LogEventsParams());

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Query.LogEvents.Should().NotBeEmpty();
    }

    private static bool IsValidEvent(LogEvent logEvent) =>
        !string.IsNullOrWhiteSpace(logEvent.Type)
        && !string.IsNullOrWhiteSpace(logEvent.Action)
        && !string.IsNullOrWhiteSpace(logEvent.User)
        && DateTime.TryParse(logEvent.Timestamp, out _);

    [Test]
    [Category("Regression")]
    [Description("21.3 Each event has type, action, user and ISO timestamp (OB §21)")]
    public async Task LogEvents_EachEventHasValidFields()
    {
        var response = await Get<LogEventsModelResponse>(WikimediaEndpoints.Api, LogEventsParams());

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Query.LogEvents.Should().OnlyContain(logEvent => IsValidEvent(logEvent));
    }
}