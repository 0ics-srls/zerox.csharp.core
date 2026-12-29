using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.Extensions.DependencyInjection;
using Zerox.Ef.Core;

namespace Zerox.Ef.Api.Tests;

// A load that is not the load of an entity's controller. In a document of its own (its group): the platform finds every
// public controller of the assembly, and the Sample's contract must not hold this one.
[ApiExplorerSettings(GroupName = OpenApiExtensionTests.DocumentName)]
[Route("api/Archive")]
public class ArchiveController : ResultController
{
    [HttpPost("search")]
    public ActionResult<Loaded> Find([FromBody] LoadOptions options) => Answer(OpResult.Ok(new Loaded { TotalCount = options.Take }));
}

// What an application says of its own in the OpenAPI document: the entity of its loads, its codes, its answers.
public class OpenApiExtensionTests : IAsyncLifetime
{
    public const string DocumentName = "own";

    private const string Unauthorized = "The key is missing or revoked.";

    private TestHost? _host;

    private TestHost Host => _host ?? throw new InvalidOperationException("InitializeAsync has not run.");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public enum ProtocolCode
    {
        BadRequest,
        InvalidKey,
        Internal,
    }

    public class ArchiveLoads : LoadResults
    {
        protected override Type? EntityOf(ControllerActionDescriptor action) =>
            action.ActionName == nameof(ArchiveController.Find) ? typeof(Doc) : base.EntityOf(action);
    }

    public class ProtocolProblems : ProblemResponses
    {
        protected override string ProblemSchema => "ProtocolProblem";

        protected override Type CodeType => typeof(ProtocolCode);

        protected override IReadOnlyList<(int Status, string Description)> EveryAnswer =>
            [.. base.EveryAnswer, (StatusCodes.Status401Unauthorized, Unauthorized)];
    }

    public async ValueTask InitializeAsync() => _host = await TestHost.StartAsync(
        app =>
        {
            app.MapControllers();
            app.MapOpenApi();
        },
        services => services.AddOpenApi(DocumentName, options =>
        {
            options.ShouldInclude = description => description.GroupName == DocumentName;
            options.AddOperationTransformer<ProtocolProblems>();
            options.AddOperationTransformer<ArchiveLoads>();
        }));

    public async ValueTask DisposeAsync() => await Host.DisposeAsync();

    // The document and, in it, the answers of the one action.
    private async Task<(JsonElement Schemas, JsonElement Responses)> DocumentAsync()
    {
        using var document = JsonDocument.Parse(await Host.Client.GetStringAsync($"/openapi/{DocumentName}.json", Ct));
        var root = document.RootElement.Clone();
        return (root.GetProperty("components").GetProperty("schemas"),
            root.GetProperty("paths").GetProperty("/api/Archive/search").GetProperty("post").GetProperty("responses"));
    }

    private static string? SchemaOf(JsonElement responses, string status, string media) =>
        responses.GetProperty(status).GetProperty("content").GetProperty(media).GetProperty("schema").GetProperty("$ref").GetString();

    [Fact]
    public async Task Should_DocumentTheLoadWithItsEntity_WhenTheApplicationNamesTheEntityOfItsAction()
    {
        var (schemas, responses) = await DocumentAsync();

        SchemaOf(responses, "200", "application/json").Should().Be("#/components/schemas/LoadResultOfDoc");
        schemas.GetProperty("LoadResultOfDoc").GetProperty("properties").GetProperty("data").GetProperty("oneOf").EnumerateArray()
            .Select(s => s.GetProperty("items").GetProperty("$ref").GetString())
            .Should().Equal("#/components/schemas/Doc", "#/components/schemas/LoadGroup");
    }

    [Fact]
    public async Task Should_DocumentEveryErrorWithTheApplicationsCodes_WhenTheProblemIsItsOwn()
    {
        var (schemas, responses) = await DocumentAsync();

        string[] errors = ["400", "401", "500"];
        errors.Select(status => SchemaOf(responses, status, "application/problem+json"))
            .Should().AllBe("#/components/schemas/ProtocolProblem");
        schemas.GetProperty("ProtocolProblem").GetProperty("properties").GetProperty(ZeroxProblemDetails.CodeMember).GetProperty("$ref").GetString()
            .Should().Be("#/components/schemas/ProtocolCode");
        schemas.GetProperty("ProtocolCode").GetProperty("enum").EnumerateArray().Select(code => code.GetString())
            .Should().Equal(Enum.GetNames<ProtocolCode>());
    }

    [Fact]
    public async Task Should_DocumentTheApplicationsAnswersOnEveryAction_WhenItAddsAStatus()
    {
        var (_, responses) = await DocumentAsync();

        responses.EnumerateObject().Select(response => response.Name).Should().BeEquivalentTo("200", "400", "401", "500");
        responses.GetProperty("401").GetProperty("description").GetString().Should().Be(Unauthorized);
    }
}
