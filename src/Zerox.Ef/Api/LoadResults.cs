using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Zerox.Ef.Core;

namespace Zerox.Ef.Api;

/// <summary>
/// The load of <see cref="EntityController{T}"/> answers <see cref="Loaded"/>, whose data the platform cannot type: the
/// response is documented as LoadResultOf&lt;T&gt; (<see cref="ZeroxOpenApi.ResultSchema"/>), data being the rows of T
/// (whole, or the fields Select asks) or the groups, which carry keys, counts and sums and never rows. An application
/// with another action that answers a Loaded derives it, names the entity of that action, and adds its class to its
/// document (AddOperationTransformer).
/// </summary>
public class LoadResults : IOpenApiOperationTransformer
{
    /// <summary>
    /// The type of the rows the action lists; null when the action is not a load. The base knows the Load of an
    /// <see cref="EntityController{T}"/>.
    /// </summary>
    protected virtual Type? EntityOf(ControllerActionDescriptor action)
    {
        ArgumentNullException.ThrowIfNull(action);
        if (action.ActionName != nameof(EntityController<>.Load))
            return null;
        for (Type? type = action.ControllerTypeInfo; type is not null; type = type.BaseType)
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(EntityController<>))
                return type.GetGenericArguments()[0];
        return null;
    }

    /// <inheritdoc/>
    public async Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(context);
        if (context.Description.ActionDescriptor is not ControllerActionDescriptor action
            || EntityOf(action) is not { } entity
            || context.Document is not { } document)
            return;

        // The entity's own schema, registered in the document under its name.
        await context.GetOrCreateSchemaAsync(entity, null, cancellationToken).ConfigureAwait(false);
        var row = new OpenApiSchemaReference(entity.Name, document);
        var group = new OpenApiSchemaReference(ZeroxOpenApi.GroupSchema, document);
        var summary = new OpenApiSchema { Type = JsonSchemaType.Array, Items = new OpenApiSchema { Type = JsonSchemaType.Number | JsonSchemaType.Null } };
        var groups = new OpenApiSchema { Type = JsonSchemaType.Array, Items = group };
        document.AddComponent(ZeroxOpenApi.GroupSchema, new OpenApiSchema
        {
            Type = JsonSchemaType.Object,
            Required = new HashSet<string> { "key", "items" },
            Properties = new Dictionary<string, IOpenApiSchema>
            {
                ["key"] = new OpenApiSchema { Type = JsonSchemaType.String | JsonSchemaType.Number | JsonSchemaType.Boolean | JsonSchemaType.Null },
                ["items"] = new OpenApiSchema { OneOf = [groups, new OpenApiSchema { Type = JsonSchemaType.Null }] },
                ["count"] = new OpenApiSchema { Type = JsonSchemaType.Integer },
                ["summary"] = summary,
            },
        });
        document.AddComponent(ZeroxOpenApi.ResultSchema(entity), new OpenApiSchema
        {
            Type = JsonSchemaType.Object,
            Required = new HashSet<string> { "data", "totalCount", "groupCount" },
            Properties = new Dictionary<string, IOpenApiSchema>
            {
                ["data"] = new OpenApiSchema { OneOf = [new OpenApiSchema { Type = JsonSchemaType.Array, Items = row }, groups] },
                ["totalCount"] = new OpenApiSchema { Type = JsonSchemaType.Integer },
                ["groupCount"] = new OpenApiSchema { Type = JsonSchemaType.Integer },
                ["summary"] = summary,
            },
        });
        if (operation.Responses?.TryGetValue("200", out var ok) == true)
            foreach (var media in ok.Content?.Values.AsEnumerable() ?? [])
                media.Schema = new OpenApiSchemaReference(ZeroxOpenApi.ResultSchema(entity), document);
    }
}
