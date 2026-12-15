using Core.Models.JsonPlaceholder;
using GenericJsonFields = Core.Models.Generic.JsonFields;
using Core.Config;
using Core.Helpers;
using System.Diagnostics;
using System.Net;
using FluentAssertions;
using static Core.Helpers.ParamHelper;
using static Core.Helpers.TestDataConstants;

namespace Api.JsonPlaceholder.Todos;

[TestFixture]
[AllureNUnit]
[Category("JsonPlaceholder")]
public class GetTodoByIdTests : JsonPlaceholderRequestHelper
{
    private const int TestTodoId = 1;
    private const int BoundaryTodoId = 100;
    private const int LastTodoId = 200;

    [Test]
    [Category("HealthCheck")]
    [Description("23.1 Status code is 200 for valid ID")]
    public async Task GetTodoById_ReturnsOk()
    {
        var response = await Get<TodoModelResponse>(JsonPlaceholderEndpoints.TodosById,
            IdParam(TestTodoId));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
    }

    [Test]
    [Category("ContractCheck")]
    [Description("23.2 Response matches expected contract")]
    public async Task GetTodoById_ResponseMatchesContract()
    {
        var response = await Get<TodoModelResponse>(JsonPlaceholderEndpoints.TodosById,
            IdParam(TestTodoId));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data.Should().NotBeNull();
        response.Data!.ShouldHaveValidContract();
    }

    [Test]
    [Category("Smoke")]
    [Description("23.3 Response body is not null")]
    public async Task GetTodoById_ReturnsNonNull()
    {
        var response = await Get<TodoModelResponse>(JsonPlaceholderEndpoints.TodosById,
            IdParam(TestTodoId));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data.Should().NotBeNull();
    }

    [Test]
    [Category("Regression")]
    [Description("23.4 Each field has valid attributes")]
    public async Task GetTodoById_HasValidFields()
    {
        var response = await Get<TodoModelResponse>(JsonPlaceholderEndpoints.TodosById,
            IdParam(TestTodoId));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.ShouldHaveValidFields();
    }

    [Test]
    [Category("Regression")]
    [Description("23.5 Response contains correct ID")]
    public async Task GetTodoById_ReturnsCorrectId()
    {
        var response = await Get<TodoModelResponse>(JsonPlaceholderEndpoints.TodosById,
            IdParam(TestTodoId));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Id.Should().Be(TestTodoId);
    }

    [Test]
    [Category("Regression")]
    [Description("23.6 Boundary ID 100 returns valid todo")]
    public async Task GetTodoById_BoundaryId_ReturnsValidTodo()
    {
        var response = await Get<TodoModelResponse>(JsonPlaceholderEndpoints.TodosById,
            IdParam(BoundaryTodoId));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Id.Should().Be(BoundaryTodoId);
        response.Data!.ShouldHaveValidFields();
    }

    [Test]
    [Category("Regression")]
    [Description("23.7 Last ID 200 returns valid todo")]
    public async Task GetTodoById_LastId_ReturnsValidTodo()
    {
        var response = await Get<TodoModelResponse>(JsonPlaceholderEndpoints.TodosById,
            IdParam(LastTodoId));

        response.ShouldHaveStatusCode(HttpStatusCode.OK);
        response.Data!.Id.Should().Be(LastTodoId);
        response.Data!.ShouldHaveValidFields();
    }

    [Test]
    [Category("Regression")]
    [Description("23.8 Repeated calls return same data")]
    public async Task GetTodoById_RepeatedCalls_ReturnSameData()
    {
        var response1 = await Get<TodoModelResponse>(JsonPlaceholderEndpoints.TodosById,
            IdParam(TestTodoId));
        var response2 = await Get<TodoModelResponse>(JsonPlaceholderEndpoints.TodosById,
            IdParam(TestTodoId));

        response1.ShouldHaveStatusCode(HttpStatusCode.OK);
        response2.ShouldHaveStatusCode(HttpStatusCode.OK);
        response1.Data!.Id.Should().Be(response2.Data!.Id);
        response1.Data!.Title.Should().Be(response2.Data!.Title);
        response1.Data!.IsCompleted.Should().Be(response2.Data!.IsCompleted);
    }

    [Test]
    [Category("Performance")]
    [Description("23.9 Response time < 5 seconds")]
    public async Task GetTodoById_ResponseTimeIsAcceptable()
    {
        var stopwatch = Stopwatch.StartNew();
        var response = await Get<TodoModelResponse>(JsonPlaceholderEndpoints.TodosById,
            IdParam(TestTodoId));
        stopwatch.Stop();

        AssertHelper.ShouldBeWithinResponseBudget(stopwatch.ElapsedMilliseconds);
    }

    [Test]
    [Category("Negative")]
    [Description("23.10 Returns 404 for non-existent ID")]
    public async Task GetTodoById_NonExistentId_ReturnsNotFound()
    {
        var allTodos = await Get<List<TodoModelResponse>>(JsonPlaceholderEndpoints.Todos);
        allTodos.ShouldHaveStatusCode(HttpStatusCode.OK);
        allTodos.Data.Should().NotBeEmpty();
        var maxTodoId = allTodos.Data!.Max(todo => todo.Id);
        var nonExistentId = maxTodoId + 1;

        var response = await Get<TodoModelResponse>(JsonPlaceholderEndpoints.TodosById,
            IdParam(nonExistentId));

        response.ShouldHaveStatusCode(HttpStatusCode.NotFound);
    }

    [Test]
    [Category("Negative")]
    [Description("23.11 Returns 404 for ID 0")]
    public async Task GetTodoById_ZeroId_ReturnsNotFound()
    {
        var response = await Get<TodoModelResponse>(JsonPlaceholderEndpoints.TodosById,
            IdParam(0));

        response.ShouldHaveStatusCode(HttpStatusCode.NotFound);
    }

    [Test]
    [Category("Negative")]
    [Description("23.12 Returns 404 for negative ID")]
    public async Task GetTodoById_NegativeId_ReturnsNotFound()
    {
        var response = await Get<TodoModelResponse>(JsonPlaceholderEndpoints.TodosById,
            IdParam(-1));

        response.ShouldHaveStatusCode(HttpStatusCode.NotFound);
    }

    [Test]
    [Category("Negative")]
    [Description("23.13 Returns 404 for non-numeric ID")]
    public async Task GetTodoById_InvalidSegment_ReturnsNotFound()
    {
        var response = await Get<TodoModelResponse>(JsonPlaceholderEndpoints.TodosById,
            [UrlSegment(GenericJsonFields.Id, NonNumericValue)]);

        response.ShouldHaveStatusCode(HttpStatusCode.NotFound);
    }

    [Test]
    [Category("Negative")]
    [Description("23.14 Returns 404 for int.MaxValue ID")]
    public async Task GetTodoById_IntMaxId_ReturnsNotFound()
    {
        var response = await Get<TodoModelResponse>(JsonPlaceholderEndpoints.TodosById,
            IdParam(int.MaxValue));

        response.ShouldHaveStatusCode(HttpStatusCode.NotFound);
    }
}
