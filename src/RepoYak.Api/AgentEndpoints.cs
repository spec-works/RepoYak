using A2A;
using A2A.AspNetCore;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Net.Http.Headers;
using SpecWorks.AiCatalog.Serialization;

namespace RepoYak.Api;

public static class AgentEndpoints
{
    public static void Map(WebApplication app, string? initialWorkspace)
    {
        var registry = app.Services.GetRequiredService<AgentRegistry>();
        var accessor = app.Services.GetRequiredService<IHttpContextAccessor>();
        app.Use(async (context, next) =>
        {
            try
            {
                await next(context);
            }
            catch (AgentRegistryException exception) when (!context.Response.HasStarted)
            {
                await Results.Problem(exception.Message, statusCode: exception.StatusCode).ExecuteAsync(context);
            }
        });
        app.MapGet("/healthz", () => Results.Ok(new { status = "ok" }));
        app.MapGet("/catalog", () => Results.Text(AiCatalogSerializer.Serialize(registry.Catalog()),
            contentType: "application/ai-catalog+json"));
        app.MapGet("/catalogs/{name}", (string name) =>
            Results.Text(AiCatalogSerializer.Serialize(registry.Catalog(name)), contentType: "application/ai-catalog+json"));
        IResult Card(string agentId, HttpContext context)
        {
            var bytes = JsonSerializer.SerializeToUtf8Bytes(registry.GetCard(agentId), A2AJsonUtilities.DefaultOptions);
            var tag = new EntityTagHeaderValue($"\"{Convert.ToHexString(SHA256.HashData(bytes))}\"");
            context.Response.GetTypedHeaders().ETag = tag;
            context.Response.Headers.CacheControl = "max-age=60";
            context.Response.Headers.XContentTypeOptions = "nosniff";
            if (EntityTagHeaderValue.TryParseList(context.Request.Headers.IfNoneMatch, out var validators)
                && validators.Any(validator => validator == EntityTagHeaderValue.Any
                    || validator.Compare(tag, useStrongComparison: false)))
            {
                return Results.StatusCode(StatusCodes.Status304NotModified);
            }
            context.Response.ContentType = "application/a2a-agent-card+json";
            context.Response.ContentLength = bytes.Length;
            return HttpMethods.IsHead(context.Request.Method) ? Results.Empty
                : Results.Bytes(bytes, contentType: "application/a2a-agent-card+json");
        }
        app.MapMethods("/agents/{agentId}/.well-known/agent-card.json", ["GET", "HEAD"], Card);
        app.MapMethods("/agents/{agentId}", ["GET", "HEAD"], Card);
        app.MapA2A(new RoutedAgentHandler(registry, accessor), "/agents/{agentId}/a2a");
        app.MapHttpA2A(new RoutedAgentHandler(registry, accessor), "/agents/{agentId}");

        if (initialWorkspace is null)
        {
            return;
        }

        // Keep the original URLs as aliases for the initial workspace, without advertising a second agent.
        string DefaultAgentId() => registry.List().FirstOrDefault(a =>
            a.WorkspacePath.Equals(initialWorkspace, OperatingSystem.IsWindows()
                ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))?.Id
            ?? throw new AgentRegistryException(404, "The initial agent is no longer registered.");
        app.MapMethods("/.well-known/agent-card.json", ["GET", "HEAD"],
            (HttpContext context) => Card(DefaultAgentId(), context));
        app.MapA2A(new RoutedAgentHandler(registry, accessor, DefaultAgentId), "/a2a");
        app.MapHttpA2A(new RoutedAgentHandler(registry, accessor, DefaultAgentId), "");
    }
}
