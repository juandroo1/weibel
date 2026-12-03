using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;

using Microsoft.Extensions.AI;

using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

using Weibel.Core.Mcp.Fixtures;

namespace Weibel.Core.Mcp;

/// <summary>
/// An MCP tool as the agents see it: the original tool with a timeout per call, a span <c>mcp.tool_call</c>,
/// optional recording and the <c>fixture_miss</c> signal of the replay mock (removed before the model sees the result).
/// </summary>
public sealed class WeibelMcpTool(McpClientTool inner, McpServerDefinition server, TimeSpan timeout, McpRecorder? recorder) : DelegatingAIFunction(inner)
{
    public const string ActivitySourceName = "Weibel.Mcp";
    public const string FixtureMissEvent = "fixture_miss";

    private static readonly ActivitySource Source = new(ActivitySourceName);

    public McpServerDefinition Server { get; } = server;

    protected override async ValueTask<object?> InvokeCoreAsync(AIFunctionArguments arguments, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(arguments);

        using var activity = Source.StartActivity($"mcp.tool_call {Name}", ActivityKind.Client);
        activity?.SetTag("mcp.server", Server.Id);
        activity?.SetTag("mcp.tool", Name);

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);
        CallToolResult result;
        try
        {
            result = await inner.CallAsync(new Dictionary<string, object?>(arguments), cancellationToken: deadline.Token);
        }
        // The transport reports the cancelled request differently (OperationCanceledException, or an HTTP error such
        // as 499 in-process), so the deadline decides.
        catch (Exception exception) when (deadline.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            activity?.SetStatus(ActivityStatusCode.Error, "timeout");
            throw new TimeoutException(
                $"{Server.DisplayName}: '{Name}' hat nicht innerhalb von {timeout.TotalSeconds:0} s geantwortet.", exception);
        }

        if (recorder is not null)
        {
            var recorded = JsonSerializer.SerializeToNode(arguments, McpJsonUtilities.DefaultOptions)?.AsObject() ?? [];
            await recorder.AppendCallAsync(Name, recorded, result, cancellationToken);
        }

        if (TakeFixtureMiss(result) is { } reason)
        {
            activity?.SetTag("weibel.fixture_miss", true);
            activity?.AddEvent(new ActivityEvent(FixtureMissEvent, tags: new ActivityTagsCollection { ["reason"] = reason }));
        }

        if (result.IsError == true)
        {
            activity?.SetStatus(ActivityStatusCode.Error, "tool error");
        }

        return ToModelValue(result);
    }

    /// <summary>Removes the mock's miss marker from <c>_meta</c> and returns its reason, or null.</summary>
    public static string? TakeFixtureMiss(CallToolResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.Meta is not { } meta || !meta.TryGetPropertyValue(McpFixtureFormat.FixtureMissMetaKey, out var reason))
        {
            return null;
        }

        meta.Remove(McpFixtureFormat.FixtureMissMetaKey);
        if (meta.Count == 0)
        {
            result.Meta = null;
        }

        return reason?.ToString() ?? "";
    }

    /// <summary>What the model sees; the same rule as <c>McpClientTool</c> in ModelContextProtocol 2.4.0.</summary>
    private object? ToModelValue(CallToolResult result)
    {
        if (result.IsError != true && result.StructuredContent is null && !HasApplicationMetadata(result.Meta))
        {
            var contents = result.Content.Select(content => content.ToAIContent(JsonSerializerOptions)).ToList();
            switch (contents.Count)
            {
                case 1 when contents[0] is { } single:
                    return single;
                case > 1 when contents.All(content => content is not null):
                    return contents;
            }
        }

        return JsonSerializer.SerializeToElement(result, McpJsonUtilities.DefaultOptions);
    }

    private static bool HasApplicationMetadata(JsonObject? meta) =>
        meta is not null && meta.Any(property => property.Key != MetaKeys.ServerInfo);
}
