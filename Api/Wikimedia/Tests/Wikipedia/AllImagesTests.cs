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
public class AllImagesTests : WikipediaRequestHelper
{
    [Test]
    [Category("HealthCheck")]
    [Description("21.1 Status code is 200 for list=allimages (OB §21)")]
    public async Task AllImages_ReturnsOk()
    {
        var response = await Get<AllImagesModelResponse>(WikimediaEndpoints.Api, AllImagesParams());

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
    }

    [Test]
    [Category("Smoke")]
    [Description("21.2 Allimages returns non-empty list (OB §21)")]
    public async Task AllImages_ReturnsNonEmptyList()
    {
        var response = await Get<AllImagesModelResponse>(WikimediaEndpoints.Api, AllImagesParams());

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Query.AllImages.Should().NotBeEmpty();
    }

    private static bool IsValidImage(AllImage image) =>
        image.Url.StartsWith("https://") && DateTime.TryParse(image.Timestamp, out _);

    [Test]
    [Category("Regression")]
    [Description("21.3 Each image has https url and ISO timestamp (OB §21)")]
    public async Task AllImages_EntriesHaveUrlAndTimestamp()
    {
        var response = await Get<AllImagesModelResponse>(WikimediaEndpoints.Api, AllImagesParams());

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Query.AllImages.Should().OnlyContain(image => IsValidImage(image));
    }
}