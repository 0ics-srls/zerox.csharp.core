using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;
using Zerox.Ef.Core;

namespace Zerox.Ef.Api;

/// <summary>
/// The OpenAPI document a client is generated from: every operation named, the load of every entity
/// documented with the entity it lists, a day typed as the day it is, the same text on every platform.
/// </summary>
public static class ZeroxOpenApi
{
    /// <summary>
    /// The name of the schema of the groups a load returns.
    /// </summary>
    public const string GroupSchema = "LoadGroup";

    /// <summary>
    /// The OpenAPI document of the application (AddOpenApi) with the transformers of Zerox.Ef. An application with
    /// codes, answers or loads of its own derives <see cref="ProblemResponses"/> or <see cref="LoadResults"/> and adds
    /// its class to the document with the platform's AddOperationTransformer.
    /// </summary>
    public static IServiceCollection AddZeroxOpenApi(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return services.AddOpenApi(options =>
        {
            options.AddOperationTransformer<OperationNames>();
            options.AddOperationTransformer<ProblemResponses>();
            options.AddOperationTransformer<LoadResults>();
            options.AddSchemaTransformer<Days>();
            options.AddDocumentTransformer<UnusedLoadResult>();
            options.AddDocumentTransformer<LineBreaks>();
        });
    }

    /// <summary>
    /// The name of the schema of the result of the load of an entity.
    /// </summary>
    public static string ResultSchema(Type entity)
    {
        ArgumentNullException.ThrowIfNull(entity);
        return "LoadResultOf" + entity.Name;
    }

    // Every controller action is named {Controller}_{Action} (Customers_Load, Customers_GetById): the
    // generated client calls its methods by that name, and the name is unique in the document.
    private class OperationNames : IOpenApiOperationTransformer
    {
        public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
        {
            if (context.Description.ActionDescriptor is ControllerActionDescriptor action)
                operation.OperationId ??= $"{action.ControllerName}_{action.ActionName}";
            return Task.CompletedTask;
        }
    }

    // A DateOnly travels through the converter of ZeroxJson, which the platform cannot read: without this
    // the schema has a format and no type, and a generated client sees an unknown value.
    private class Days : IOpenApiSchemaTransformer
    {
        public Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
        {
            var type = context.JsonTypeInfo.Type;
            if (type == typeof(DateOnly))
                (schema.Type, schema.Format) = (JsonSchemaType.String, "date");
            else if (type == typeof(DateOnly?))
                (schema.Type, schema.Format) = (JsonSchemaType.String | JsonSchemaType.Null, "date");
            return Task.CompletedTask;
        }
    }

    // Loaded, the declared type of every load, stays in the document only while a response
    // still uses it: its data has no type, and a generated client would carry it as unknown.
    private class UnusedLoadResult : IOpenApiDocumentTransformer
    {
        public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
        {
            var used = document.Paths?.Values
                .SelectMany(p => p.Operations?.Values.AsEnumerable() ?? [])
                .SelectMany(o => o.Responses?.Values.AsEnumerable() ?? [])
                .SelectMany(r => r.Content?.Values.AsEnumerable() ?? [])
                .Any(m => m.Schema is OpenApiSchemaReference { Reference.Id: nameof(Loaded) }) ?? false;
            if (!used)
                document.Components?.Schemas?.Remove(nameof(Loaded));
            return Task.CompletedTask;
        }
    }

    // The texts of the document break lines with LF, whatever machine built it: the compiler writes the XML
    // documentation the summaries come from with that machine's line endings, and a contract that changes
    // with the build machine regenerates every client for nothing. Last, after every other transformer.
    private class LineBreaks : IOpenApiDocumentTransformer
    {
        public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
        {
            new OpenApiWalker(new Texts()).Walk(document);
            return Task.CompletedTask;
        }

        private class Texts : OpenApiVisitorBase
        {
            public override void Visit(OpenApiInfo info) => info.Description = Lf(info.Description);

            public override void Visit(OpenApiTag tag) => tag.Description = Lf(tag.Description);

            public override void Visit(OpenApiOperation operation)
            {
                operation.Summary = Lf(operation.Summary);
                operation.Description = Lf(operation.Description);
            }

            public override void Visit(IOpenApiParameter parameter)
            {
                if (parameter is OpenApiParameter own)
                    own.Description = Lf(own.Description);
            }

            public override void Visit(IOpenApiRequestBody requestBody)
            {
                if (requestBody is OpenApiRequestBody own)
                    own.Description = Lf(own.Description);
            }

            public override void Visit(IOpenApiResponse response)
            {
                if (response is OpenApiResponse own)
                    own.Description = Lf(own.Description);
            }

            public override void Visit(IOpenApiHeader header)
            {
                if (header is OpenApiHeader own)
                    own.Description = Lf(own.Description);
            }

            public override void Visit(IOpenApiSchema schema)
            {
                if (schema is OpenApiSchema own)
                {
                    own.Title = Lf(own.Title);
                    own.Description = Lf(own.Description);
                }
            }

            private static string? Lf(string? text) => text?.ReplaceLineEndings("\n");
        }
    }
}
