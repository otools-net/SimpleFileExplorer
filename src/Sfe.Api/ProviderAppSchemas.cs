using Microsoft.OpenApi;
using Otools.Net.Sfe.Core.Connections.SignIns;
using Otools.Net.Sfe.Core.Settings.Models;

namespace Otools.Net.Sfe.Api;

/// <summary>
/// The settings of the providers' apps in the OpenAPI document: <see cref="ConnectionSettings.Apps"/> is extension
/// data, which the generator can't describe, so each app gets its schema (<c>DropboxSettings</c>, a nullable text per
/// field) and a property of <c>ConnectionSettings</c> naming it, as when they were classes: the v1 baseline keeps
/// them.
/// </summary>
internal static class ProviderAppSchemas
{
    private const string Owner = nameof(ConnectionSettings);

    public static void Add(OpenApiDocument document)
    {
        if (document.Components?.Schemas is not { } schemas || !schemas.TryGetValue(Owner, out var found))
            return;
        if (found is not OpenApiSchema settings)
            return;

        settings.Properties ??= new Dictionary<string, IOpenApiSchema>();
        foreach (var app in ProviderApps.All)
        {
            var name = SchemaName(app.Kind);
            schemas[name] = new OpenApiSchema
            {
                Type = JsonSchemaType.Object,
                Properties = app.Fields.ToDictionary(
                    field => field.Id,
                    field => (IOpenApiSchema)new OpenApiSchema { Type = JsonSchemaType.Null | JsonSchemaType.String }
                ),
            };
            settings.Properties[app.Kind] = new OpenApiSchemaReference(name, document);
        }
    }

    /// <summary><c>dropbox</c> → <c>DropboxSettings</c>, <c>google-drive</c> → <c>GoogleDriveSettings</c>.</summary>
    private static string SchemaName(string kind) =>
        string.Concat(kind.Split('-').Select(part => char.ToUpperInvariant(part[0]) + part[1..])) + "Settings";
}
