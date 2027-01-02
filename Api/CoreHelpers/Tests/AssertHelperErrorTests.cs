using System.Net;
using Core.Helpers;
using Core.Models.Generic;
using FluentAssertions;
using RestSharp;

namespace Api.CoreHelpers;

[TestFixture]
[AllureNUnit]
[Category("Core")]
public class AssertHelperErrorTests
{
    private const string NotFoundBody = "{\"" + JsonFields.Message + "\":\"Not Found\"}";
    private const string EmptyMessageBody = "{\"" + JsonFields.Message + "\":\"\"}";

    [Test]
    [Category("Negative")]
    public void ShouldHaveError_EmptyMessage_Throws()
    {
        var response = new RestResponse
        {
            StatusCode = HttpStatusCode.NotFound,
            Content = EmptyMessageBody
        };

        var act = () => response.ShouldHaveError(HttpStatusCode.NotFound, string.Empty);

        act.Should().Throw<AssertionException>();
    }

    [Test]
    [Category("Regression")]
    public void ShouldHaveError_ValidErrorBody_ReturnsParsedModel()
    {
        var response = new RestResponse
        {
            StatusCode = HttpStatusCode.NotFound,
            Content = NotFoundBody
        };

        var error = response.ShouldHaveError(HttpStatusCode.NotFound, "Not Found");

        error.Message.Should().Be("Not Found");
    }

    [TestCase(HttpStatusCode.OK, HttpStatusCode.NotFound, NotFoundBody, "Not Found",
        TestName = "ShouldHaveError_WrongStatus_Throws")]
    [TestCase(HttpStatusCode.NotFound, HttpStatusCode.NotFound, "   ", "Not Found",
        TestName = "ShouldHaveError_EmptyBody_Throws")]
    [TestCase(HttpStatusCode.NotFound, HttpStatusCode.NotFound, NotFoundBody, "Gone",
        TestName = "ShouldHaveError_MessageMismatch_Throws")]
    [Category("Negative")]
    public void ShouldHaveError_InvalidError_Throws(
        HttpStatusCode actualStatus,
        HttpStatusCode expectedStatus,
        string content,
        string expectedMessage)
    {
        var response = new RestResponse
        {
            StatusCode = actualStatus,
            Content = content
        };

        var act = () => response.ShouldHaveError(expectedStatus, expectedMessage);

        act.Should().Throw<AssertionException>();
    }

    [Test]
    [Category("Negative")]
    public void ShouldHaveError_NullContent_Throws()
    {
        var response = new RestResponse
        {
            StatusCode = HttpStatusCode.NotFound,
            Content = null
        };

        var act = () => response.ShouldHaveError(HttpStatusCode.NotFound, "Not Found");

        act.Should().Throw<AssertionException>();
    }

    [Test]
    [Category("Negative")]
    public void ShouldHaveError_JsonNullBody_ThrowsInvalidOperation()
    {
        var response = new RestResponse
        {
            StatusCode = HttpStatusCode.NotFound,
            Content = "null"
        };

        var act = () => response.ShouldHaveError(HttpStatusCode.NotFound, "Not Found");

        act.Should().Throw<InvalidOperationException>();
    }

    [Test]
    [Category("Regression")]
    public void ShouldHaveStatusCode_OneOfMatch_DoesNotThrow()
    {
        var response = new RestResponse { StatusCode = HttpStatusCode.NotFound };

        var act = () => response.ShouldHaveStatusCode(HttpStatusCode.NotFound, HttpStatusCode.Gone);

        act.Should().NotThrow();
    }

    [Test]
    [Category("Negative")]
    public void ShouldHaveStatusCode_OneOfNoMatch_Throws()
    {
        var response = new RestResponse { StatusCode = HttpStatusCode.InternalServerError };

        var act = () => response.ShouldHaveStatusCode(HttpStatusCode.NotFound, HttpStatusCode.Gone);

        act.Should().Throw<AssertionException>();
    }
}
