using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Zerox.Ef.Api;

/// <summary>
/// The answers the platform cannot see, all errors as the one ProblemDetails of AddZeroxProblemDetails: 400 and 500 on
/// every action (the error middleware, a failed binding), and those of the actions of
/// <see cref="EntityController{T}"/> — 201 of a creation, 204 of a deletion, 404 of a missing row, 409 of a stale
/// Version. An error an action declares is documented as the same ProblemDetails. An application whose errors carry
/// codes of its own, or whose every action has one more answer, derives it and adds its class to its document
/// (AddOperationTransformer).
/// </summary>
// Declared here and not with attributes: an attribute on the base would hide the success answer the platform infers
// for every action of a project.
public class ProblemResponses : IOpenApiOperationTransformer
{
    private const string ProblemMediaType = "application/problem+json";

    /// <summary>
    /// The name of the schema of an error in the document.
    /// </summary>
    protected virtual string ProblemSchema => nameof(ProblemDetails);

    /// <summary>
    /// The enum of the codes an error carries in its <see cref="ZeroxProblemDetails.CodeMember"/>.
    /// </summary>
    protected virtual Type CodeType => typeof(ApiErrorCode);

    /// <summary>
    /// The errors every action answers, each with its words; one an action declares keeps its own.
    /// </summary>
    protected virtual IReadOnlyList<(int Status, string Description)> EveryAnswer { get; } =
    [
        (StatusCodes.Status400BadRequest, "The request is invalid: the detail says why."),
        (StatusCodes.Status500InternalServerError, "An unexpected error."),
    ];

    /// <inheritdoc/>
    public async Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(context);
        if (context.Description.ActionDescriptor is not ControllerActionDescriptor action || context.Document is not { } document)
            return;

        await ProblemSchemaAsync(document, context, cancellationToken).ConfigureAwait(false);
        var responses = operation.Responses ??= [];
        foreach (var (status, description) in EveryAnswer)
            responses.TryAdd(status.ToString(CultureInfo.InvariantCulture), Problem(document, description));

        if (action.MethodInfo.GetBaseDefinition().DeclaringType is { IsGenericType: true } declaring
            && declaring.GetGenericTypeDefinition() == typeof(EntityController<>))
        {
            switch (action.ActionName)
            {
                case nameof(EntityController<>.Create):
                    if (responses.Remove("200", out var created))
                        responses["201"] = created;
                    break;
                case nameof(EntityController<>.Delete):
                    responses.Remove("200");
                    responses["204"] = new OpenApiResponse { Description = "Deleted." };
                    responses["404"] = Problem(document, "No row with that Id.");
                    responses["409"] = Problem(document, "The row was changed by another user.");
                    break;
                case nameof(EntityController<>.GetById):
                    responses["404"] = Problem(document, "No row with that Id.");
                    break;
                case nameof(EntityController<>.Update):
                    responses["404"] = Problem(document, "No row with that Id.");
                    responses["409"] = Problem(document, "The row was changed by another user.");
                    break;
            }
        }

        foreach (var (status, response) in responses.ToList())
            if (int.TryParse(status, CultureInfo.InvariantCulture, out var code) && code >= StatusCodes.Status400BadRequest)
                responses[status] = Problem(document, response.Description ?? "An error.");
    }

    // The platform's ProblemDetails schema with the members AddZeroxProblemDetails and the framework add:
    // the code of the domain, and the errors per field of a failed binding.
    private async Task ProblemSchemaAsync(OpenApiDocument document, OpenApiOperationTransformerContext context, CancellationToken ct)
    {
        if (document.Components?.Schemas?.TryGetValue(ProblemSchema, out var existing) == true && existing is OpenApiSchema { Properties: { } known } && known.ContainsKey(ZeroxProblemDetails.CodeMember))
            return;
        if (document.Components?.Schemas?.ContainsKey(CodeType.Name) != true)
            document.AddComponent(CodeType.Name, await context.GetOrCreateSchemaAsync(CodeType, null, ct).ConfigureAwait(false));
        var problem = await context.GetOrCreateSchemaAsync(typeof(ProblemDetails), null, ct).ConfigureAwait(false);
        problem.Properties ??= new Dictionary<string, IOpenApiSchema>();
        problem.Properties[ZeroxProblemDetails.CodeMember] = new OpenApiSchemaReference(CodeType.Name, document);
        problem.Properties["errors"] = new OpenApiSchema
        {
            Type = JsonSchemaType.Object,
            AdditionalProperties = new OpenApiSchema { Type = JsonSchemaType.Array, Items = new OpenApiSchema { Type = JsonSchemaType.String } },
        };
        document.Components ??= new OpenApiComponents();
        document.Components.Schemas ??= new Dictionary<string, IOpenApiSchema>();
        document.Components.Schemas[ProblemSchema] = problem;
    }

    private OpenApiResponse Problem(OpenApiDocument document, string description) => new()
    {
        Description = description,
        Content = new Dictionary<string, OpenApiMediaType>
        {
            [ProblemMediaType] = new() { Schema = new OpenApiSchemaReference(ProblemSchema, document) },
        },
    };
}
