using Core.Config;
using Core.Helpers;
using Core.Helpers.GitHub;
using FluentAssertions;

namespace Api.CoreHelpers;

[TestFixture]
[AllureNUnit]
[Category("Core")]
public class GitHubParamHelperTests
{
    [Test]
    [Description("ParseRepo splits a full repository name into owner and repo")]
    [Category("Regression")]
    public void ParseRepo_FullName_SplitsOwnerAndRepo()
    {
        var (owner, repo) = GitHubParamHelper.ParseRepo("octocat/hello-world");

        owner.Should().Be("octocat");
        repo.Should().Be("hello-world");
    }

    [Test]
    [Description("Mercy preview params carry the Accept header declared in GitHubHeaders")]
    [Category("Regression")]
    public void MercyPreviewParam_ReturnsAcceptHeaderParameter()
    {
        var parameters = GitHubParamHelper.MercyPreviewParam();

        var parameter = parameters.Should().ContainSingle().Subject;
        parameter.Type.Should().Be(ParamType.Header);
        parameter.Key.Should().Be(GitHubHeaders.Accept);
        parameter.Value.Should().Be(GitHubEndpoints.MercyPreviewAccept);
    }
}
