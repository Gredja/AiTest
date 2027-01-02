using Core.Helpers;
using FluentAssertions;

namespace Api.CoreHelpers;

[TestFixture]
[AllureNUnit]
[Category("Core")]
public class AssertHelperMatchTests
{
    [Test]
    [Category("Regression")]
    public void ShouldMatchRequest_EqualValues_DoesNotThrow()
    {
        var request = new Request { Title = "title", Id = 10 };
        var response = new Response { Title = "title", Id = 10 };

        var act = () => response.ShouldMatchRequest(request);

        act.Should().NotThrow();
    }

    [Test]
    [Category("Negative")]
    public void ShouldMatchRequest_StringMismatch_Throws()
    {
        var request = new Request { Title = "expected", Id = 10 };
        var response = new Response { Title = "actual", Id = 10 };

        var act = () => response.ShouldMatchRequest(request);

        act.Should().Throw<AssertionException>();
    }

    [Test]
    [Category("Negative")]
    public void ShouldMatchRequest_MissingResponseProperty_Throws()
    {
        var request = new Request { Title = "title", Extra = "value" };
        var response = new Response { Title = "title" };

        var act = () => response.ShouldMatchRequest(request);

        act.Should().Throw<AssertionException>();
    }

    [Test]
    [Category("Regression")]
    public void ShouldMatchRequest_NullRequestFields_AreSkipped()
    {
        var request = new Request { Title = null, Id = null, Extra = null };
        var response = new Response { Title = "anything" };

        var act = () => response.ShouldMatchRequest(request);

        act.Should().NotThrow();
    }

    [Test]
    [Category("Negative")]
    public void ShouldMatchRequest_StringCaseDifference_Throws()
    {
        var request = new Request { Title = "Expected" };
        var response = new Response { Title = "expected" };

        var act = () => response.ShouldMatchRequest(request);

        act.Should().Throw<AssertionException>();
    }

    [Test]
    [Category("Regression")]
    public void ShouldMatchRequest_EqualNestedPayload_DoesNotThrow()
    {
        var request = new Request { Payload = new Payload { Count = 3 } };
        var response = new Response { Payload = new Payload { Count = 3 } };

        var act = () => response.ShouldMatchRequest(request);

        act.Should().NotThrow();
    }

    [Test]
    [Category("Negative")]
    public void ShouldMatchRequest_NestedPayloadMismatch_Throws()
    {
        var request = new Request { Payload = new Payload { Count = 3 } };
        var response = new Response { Payload = new Payload { Count = 4 } };

        var act = () => response.ShouldMatchRequest(request);

        act.Should().Throw<AssertionException>();
    }

    [Test]
    [Description("Scalar request values are compared with exact equality, not structural equivalence")]
    [Category("Regression")]
    public void ShouldMatchRequest_StringLikeResponseValue_UsesExactEquality()
    {
        var request = new ExactRequest { Code = "expected" };
        var response = new ExactResponse { Code = new StringLikeValue() };

        var act = () => response.ShouldMatchRequest(request);

        act.Should().NotThrow();
    }

    [Test]
    [Description("A null response fails the match before any field comparison")]
    [Category("Negative")]
    public void ShouldMatchRequest_NullResponse_Throws()
    {
        Response? response = null;
        var request = new Request { Title = null, Id = null, Payload = null };

        var act = () => response!.ShouldMatchRequest(request);

        act.Should().Throw<AssertionException>();
    }

    [Test]
    [Description("A null request fails the match before any field comparison")]
    [Category("Negative")]
    public void ShouldMatchRequest_NullRequest_Throws()
    {
        var response = new Response { Title = "title" };
        Request? request = null;

        var act = () => response.ShouldMatchRequest(request!);

        act.Should().Throw<AssertionException>();
    }

    private sealed class Request
    {
        public string? Title { get; set; }
        public int? Id { get; set; }
        public string? Extra { get; set; }
        public Payload? Payload { get; set; }
    }

    private sealed class Response
    {
        public string? Title { get; set; }
        public int? Id { get; set; }
        public Payload? Payload { get; set; }
    }

    private sealed class Payload
    {
        public int Count { get; set; }
    }

    private sealed class ExactRequest
    {
        public string? Code { get; set; }
    }

    private sealed class ExactResponse
    {
        public StringLikeValue Code { get; set; } = new();
    }

    private sealed class StringLikeValue
    {
        public override bool Equals(object? obj) => obj is string;

        public override int GetHashCode() => 0;
    }
}
