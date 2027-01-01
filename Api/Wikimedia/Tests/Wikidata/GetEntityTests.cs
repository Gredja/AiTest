using System.Net;
using Core.Config;
using Core.Helpers;
using Core.Models.Wikimedia;
using FluentAssertions;
using static Api.Wikimedia.Helpers.WikimediaTestData;
using static Api.Wikimedia.Helpers.WikimediaParamHelper;

namespace Api.Wikimedia.Wikidata;

[TestFixture]
[AllureNUnit]
[NonParallelizable]
[Category("Wikidata")]
public class GetEntityTests : WikidataRequestHelper
{
    private static IEnumerable<TestCaseData> LabelCases()
    {
        foreach (var (id, label) in ExistingEntities)
        {
            yield return new TestCaseData(id, label).SetName($"GetEntity_ReturnsExpectedLabel({id})");
        }
    }

    private static IEnumerable<TestCaseData> MissingIdCases()
    {
        foreach (var id in MissingEntityIds)
        {
            yield return new TestCaseData(id).SetName($"GetEntity_MissingId_ReturnsNoSuchEntity({id})");
        }
    }

    [Test]
    [Category("HealthCheck")]
    [Description("8.1 Status code is 200 for existing entity")]
    public async Task GetEntity_ReturnsOk()
    {
        var response = await Get<EntitiesModelResponse>(
            WikimediaEndpoints.Api,
            EntityParams(WikimediaEndpoints.ExistingWikidataEntityId));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
    }

    [Test]
    [Category("Smoke")]
    [Description("8.2 Existing entity has id Q6 (OB §8)")]
    public async Task GetEntity_ReturnsExistingId()
    {
        var response = await Get<EntitiesModelResponse>(
            WikimediaEndpoints.Api,
            EntityParams(WikimediaEndpoints.ExistingWikidataEntityId));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Entities.Should().ContainKey(WikimediaEndpoints.ExistingWikidataEntityId);
        response.Data.Entities[WikimediaEndpoints.ExistingWikidataEntityId].Id
            .Should().Be(WikimediaEndpoints.ExistingWikidataEntityId);
    }

    [Test]
    [Category("Smoke")]
    [Description("8.3 Q6 has non-empty English label (OB §8)")]
    public async Task GetEntity_ReturnsEnglishLabel()
    {
        var response = await Get<EntitiesModelResponse>(
            WikimediaEndpoints.Api,
            EntityParams(WikimediaEndpoints.ExistingWikidataEntityId));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        var entity = response.Data!.Entities[WikimediaEndpoints.ExistingWikidataEntityId];
        entity.Labels.Should().ContainKey(WikidataLabelLanguage);
        entity.Labels[WikidataLabelLanguage].Value.Should().NotBeNullOrWhiteSpace();
    }

    [Test]
    [Category("Smoke")]
    [TestCaseSource(nameof(LabelCases))]
    [Description("8.8 Five known entities return their expected labels (OB §25 data rows)")]
    public async Task GetEntity_ReturnsExpectedLabel(string id, string expectedLabel)
    {
        var response = await Get<EntitiesModelResponse>(
            WikimediaEndpoints.Api,
            EntityParams(id));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        var entity = response.Data!.Entities[id];
        entity.Labels[WikidataLabelLanguage].Value.Should().Be(expectedLabel);
    }

    [Test]
    [Category("Smoke")]
    [TestCaseSource(nameof(MissingIdCases))]
    [Description("8.9 Test-instance-missing entities carry the missing marker (OB §25 data rows)")]
    public async Task GetEntity_MissingOnTestInstance_HasMarker(string id)
    {
        var response = await Get<EntitiesModelResponse>(
            WikimediaEndpoints.Api,
            EntityParams(id));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Entities[id].Missing.Should().NotBeNull();
    }

    [Test]
    [Category("Regression")]
    [Description("8.4 Entity has claims dictionary, may be empty (OB §8)")]
    public async Task GetEntity_HasClaimsDictionary()
    {
        var response = await Get<EntitiesModelResponse>(
            WikimediaEndpoints.Api,
            EntityParams(WikimediaEndpoints.ExistingWikidataEntityId));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Entities[WikimediaEndpoints.ExistingWikidataEntityId].Claims.Should().NotBeNull();
    }

    [Test]
    [Category("Regression")]
    [Description("8.10 Multi-id request returns every requested key (OB §25)")]
    public async Task GetEntity_MultiIdReturnsAllKeys()
    {
        var response = await Get<EntitiesModelResponse>(
            WikimediaEndpoints.Api,
            EntityParams("Q6|Q31"));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Entities.Should().ContainKeys("Q6", "Q31");
    }

    [Test]
    [Category("Smoke")]
    [Description("8.11 Q31 has an English description (OB §25)")]
    public async Task GetEntity_ReturnsDescription()
    {
        var response = await Get<EntitiesModelResponse>(
            WikimediaEndpoints.Api,
            EntityParams("Q31", "labels|descriptions"));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        var entity = response.Data!.Entities["Q31"];
        entity.Descriptions.Should().ContainKey(WikidataLabelLanguage);
        entity.Descriptions[WikidataLabelLanguage].Value.Should().NotBeNullOrWhiteSpace();
    }

    [Test]
    [Category("Regression")]
    [Description("8.12 P31 is a property entity with url datatype (OB §25)")]
    public async Task GetEntity_PropertyEntityHasTypeProperty()
    {
        var response = await Get<EntitiesModelResponse>(
            WikimediaEndpoints.Api,
            EntityParams(WikidataPropertyId));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        var entity = response.Data!.Entities[WikidataPropertyId];
        entity.Type.Should().Be("property");
        entity.Datatype.Should().Be("url");
    }

    [Test]
    [Category("Regression")]
    [Description("8.13 props=info exposes lastrevid > 0 and modified timestamp (OB §25)")]
    public async Task GetEntity_PropsInfoHasRevisionData()
    {
        var response = await Get<EntitiesModelResponse>(
            WikimediaEndpoints.Api,
            EntityParams(WikimediaEndpoints.ExistingWikidataEntityId, "info"));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        var entity = response.Data!.Entities[WikimediaEndpoints.ExistingWikidataEntityId];
        entity.Lastrevid.Should().BePositive();
        DateTime.TryParse(entity.Modified, out _).Should().BeTrue($"modified must be ISO 8601, got '{entity.Modified}'");
    }

    [Test]
    [Category("Regression")]
    [Description("8.14 Unknown props value warns but still returns the entity (OB §25 warning class)")]
    public async Task GetEntity_BadPropsWarnsAndStillReturns()
    {
        var response = await Get<EntitiesModelResponse>(
            WikimediaEndpoints.Api,
            EntityParams(WikimediaEndpoints.ExistingWikidataEntityId, "bogusprop"));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Content.Should().Contain("warnings", "an unrecognized props value must warn, not error");
        response.Data!.Entities.Should().ContainKey(WikimediaEndpoints.ExistingWikidataEntityId);
    }

    [Test]
    [Category("Negative")]
    [Description("8.5 Non-existent entity returns no-such-entity (OB §8 negative)")]
    public async Task GetEntity_MissingId_ReturnsNoSuchEntity()
    {
        var response = await Get<ApiErrorModelResponse>(
            WikimediaEndpoints.Api,
            EntityParams(WikimediaEndpoints.MissingWikidataEntityId));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Error.Code.Should().Be(ErrorNoSuchEntity);
        response.Data.Error.Info.Should().Contain(WikimediaEndpoints.MissingWikidataEntityId);
    }

    [Test]
    [Category("Negative")]
    [Description("8.6 Malformed entity id returns no-such-entity (OB §8 negative)")]
    public async Task GetEntity_MalformedId_ReturnsNoSuchEntity()
    {
        var response = await Get<ApiErrorModelResponse>(
            WikimediaEndpoints.Api,
            EntityParams(WikimediaEndpoints.MalformedWikidataEntityId));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Error.Code.Should().Be(ErrorNoSuchEntity);
        response.Data.Error.Info.Should().Contain(WikimediaEndpoints.MalformedWikidataEntityId);
    }

    [Test]
    [Category("Negative")]
    [Description("8.7 wbgetentities without ids returns param-missing (OB §8 negative)")]
    public async Task GetEntity_WithoutIds_ReturnsParamMissing()
    {
        var response = await Get<ApiErrorModelResponse>(
            WikimediaEndpoints.Api,
            QueryParams(WikimediaEndpoints.ActionGetEntities));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Error.Code.Should().Be(ErrorParamMissing);
    }
    [Test]
    [Category("Performance")]
    [Description("8.15 Response time < 5 seconds")]
    public async Task GetEntity_ResponseTimeIsAcceptable()
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var response = await Get<EntitiesModelResponse>(
            WikimediaEndpoints.Api,
            EntityParams(WikimediaEndpoints.ExistingWikidataEntityId));
        stopwatch.Stop();

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        AssertHelper.ShouldBeWithinResponseBudget(stopwatch.ElapsedMilliseconds);
    }
}