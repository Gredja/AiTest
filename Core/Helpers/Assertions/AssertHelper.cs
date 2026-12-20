using System.Net;
using System.Reflection;
using System.Text.Json;
using Core.Attributes;
using Core.Config;
using Core.Models.Generic;
using FluentAssertions;
using FluentAssertions.Execution;
using NUnit.Framework;
using RestSharp;

namespace Core.Helpers;

public static class AssertHelper
{
    public const string JsonContentType = "application/json";

    private const int GitShaLength = 40;

    // Live-service wall-clock is informational: a slow external API must not fail the suite
    public static void ShouldBeWithinResponseBudget(long elapsedMilliseconds)
    {
        if (elapsedMilliseconds >= TestConfig.MaxResponseTimeMs)
        {
            Assert.Inconclusive(
                $"response took {elapsedMilliseconds} ms — over the {TestConfig.MaxResponseTimeMs} ms budget; informational on live services");
        }
    }

    // Visibility timeout on a live service is informational, never a hard fail
    // (Rules/test-practices → Waiting: timeout → Inconclusive with Elapsed/Attempts/LastValue)
    public static void ShouldBeVisibleWithinTimeout<T>(WaitResult<T> result, string because)
        where T : RestResponse
    {
        if (!result.IsSuccess)
        {
            Assert.Inconclusive($"{because} — {WaitDiagnosticsHelper.Describe(result)}");
        }
    }

    public static void MarkInconclusive(string reason) => Assert.Inconclusive(reason);

    public static bool IsGitSha(this string sha) =>
        sha is { Length: GitShaLength }
        && sha.All(character => character is >= '0' and <= '9' or >= 'a' and <= 'f');

    public static void ShouldHaveValidSha(this string sha) =>
        IsGitSha(sha).Should().BeTrue($"'{sha}' must be a {GitShaLength}-char lowercase hex git sha");

    public static void ShouldHaveStatusCode(this RestResponse response, HttpStatusCode expected) =>
        response.StatusCode.Should().Be(expected);

    public static HttpStatusCode ShouldHaveStatusCode(this RestResponse response, params HttpStatusCode[] expected)
    {
        response.StatusCode.Should().BeOneOf(expected);

        return response.StatusCode;
    }

    public static void ShouldHaveStatusCode(this HttpStatusCode statusCode, HttpStatusCode expected) =>
        statusCode.Should().Be(expected);

    public static void ShouldHaveStatusCode(this HttpStatusCode statusCode, HttpStatusCode expected, string because) =>
        statusCode.Should().Be(expected, because);

    public static ErrorMessageModelResponse ShouldHaveError(
        this RestResponse response, HttpStatusCode expected, string expectedMessage)
    {
        response.StatusCode.Should().Be(expected);

        var content = response.Content ?? string.Empty;
        content.Should().NotBeNullOrWhiteSpace("error response must carry a body");

        var error = JsonSerializer.Deserialize<ErrorMessageModelResponse>(content)
            ?? throw new InvalidOperationException("error body must be valid JSON");
        error.Message.Should().NotBeNullOrWhiteSpace("error message must be readable and explain the problem");
        error.Message.Should().Be(expectedMessage, "error message must match the documented Observable Behaviour value");

        return error;
    }

    public static void ShouldHaveValidContract<T>(this T entity) where T : class
    {
        using (new AssertionScope())
        {
            entity.Should().BeJsonSerializable();
            entity.ShouldHaveValidFields();
        }
    }

    public static void ShouldHaveValidFields<T>(this T entity) where T : class
    {
        entity.Should().NotBeNull();

        using (new AssertionScope())
        {
            var properties = typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance);

            foreach (var property in properties)
            {
                var value = property.GetValue(entity);

                foreach (var attribute in property.GetCustomAttributes())
                {
                    ValidateProperty(property.Name, value, attribute);
                }
            }
        }
    }

    public static void ShouldMatchRequest<TRequest, TResponse>(this TResponse response, TRequest request)
        where TRequest : class
        where TResponse : class
    {
        response.Should().NotBeNull();
        request.Should().NotBeNull();

        var requestProperties = typeof(TRequest).GetProperties(BindingFlags.Public | BindingFlags.Instance);
        var responseProperties = typeof(TResponse).GetProperties(BindingFlags.Public | BindingFlags.Instance);

        using (new AssertionScope())
        {
            foreach (var requestProperty in requestProperties)
            {
                var requestValue = requestProperty.GetValue(request);
                if (requestValue is null)
                {
                    continue;
                }

                CompareMatchingProperty(response, requestProperty, requestValue, responseProperties);
            }
        }
    }

    private static void CompareMatchingProperty<TResponse>(
        TResponse response,
        PropertyInfo requestProperty,
        object requestValue,
        PropertyInfo[] responseProperties)
        where TResponse : class
    {
        var responseProperty = responseProperties.FirstOrDefault(property =>
            property.Name.Equals(requestProperty.Name, StringComparison.OrdinalIgnoreCase));

        if (responseProperty is null)
        {
            responseProperty.Should().NotBeNull(
                $"response should have property '{requestProperty.Name}' matching request");
        }
        else
        {
            var responseValue = responseProperty.GetValue(response);
            CompareValues(responseValue, requestValue, responseProperty.Name);
        }
    }

    private static void CompareValues(object? responseValue, object? requestValue, string propertyName)
    {
        var because = $"response.{propertyName} should match request.{propertyName}";

        if (requestValue is string or ValueType)
        {
            responseValue.Should().Be(requestValue, because);

            return;
        }

        responseValue.Should().BeEquivalentTo(requestValue, because);
    }

    private static void ValidateProperty(string name, object? value, Attribute attribute)
    {
        switch (attribute)
        {
            case RequiredFieldAttribute:
                ValidateRequiredField(name, value);
                break;

            case PositiveIdAttribute:
                ValidatePositiveId(name, value);
                break;

            case ValueRangeAttribute range:
                ValidateValueRange(name, value, range);
                break;
        }
    }

    private const string RequiredFieldReason = "is marked [RequiredField]";
    private const string PositiveIdReason = "is marked [PositiveId]";

    private static void ValidateRequiredField(string name, object? value)
    {
        value.Should().NotBeNull($"{name} {RequiredFieldReason}");
        if (value is string text)
        {
            text.Should().NotBeNullOrWhiteSpace($"{name} {RequiredFieldReason}");
        }
    }

    private static void ValidatePositiveId(string name, object? value)
    {
        value.Should().NotBeNull($"{name} {PositiveIdReason}");
        Convert.ToDouble(value).Should().BeGreaterThan(0, $"{name} {PositiveIdReason}");
    }

    private static void ValidateValueRange(string name, object? value, ValueRangeAttribute range)
    {
        value.Should().NotBeNull($"{name} is marked [ValueRange]");
        var doubleValue = Convert.ToDouble(value);
        if (range.Min != double.MinValue)
        {
            doubleValue.Should().BeGreaterThanOrEqualTo(range.Min, $"{name} min is {range.Min}");
        }
        if (range.Max != double.MaxValue)
        {
            doubleValue.Should().BeLessThanOrEqualTo(range.Max, $"{name} max is {range.Max}");
        }
    }
}
