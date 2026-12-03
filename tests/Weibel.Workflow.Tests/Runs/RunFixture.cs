using System.Text.Json;

using Microsoft.Extensions.AI;

using Weibel.Core.Configuration;
using Weibel.Core.Mcp;
using Weibel.Core.Requests;
using Weibel.Workflow.Runs;

namespace Weibel.Tests.Shared;

/// <summary>
/// A whole run without cost: both mocks with the fixture set <c>bahninfrastruktur</c>, fake models per role and a
/// temporary data directory. Also linked into the CLI tests.
/// </summary>
internal sealed class RunFixture : IAsyncDisposable
{
    public const string Set = "bahninfrastruktur";
    public const string Source = "transcript:333119@de";
    public const string Sentence = "David Roth (S, NR) nannte die Schweiz am 26.02.2024 ein stolzes Eisenbahnland.";

    /// <summary>Clock for the intake: a few days before the appointment.</summary>
    public static readonly DateTimeOffset Now = new(2026, 12, 3, 9, 0, 0, TimeSpan.FromHours(1));

    /// <summary>Appointment 08.12.2026 10:00, buffer 30: arrive in Bern by 09:30, as recorded in the set.</summary>
    public static readonly BriefingRequest Request = new(
        new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.FromHours(1)), "Muri bei Bern", "Bern", "Ausbau Bahninfrastruktur", null, BriefingLanguage.De, 30, 10);

    public MockServer Parlament { get; } = new("parlament");

    public MockServer Perron { get; } = new("perron");

    public DirectoryInfo Data { get; } = Directory.CreateTempSubdirectory("weibel-data-");

    public RunStore Store => new(Data.FullName);

    /// <summary>Environment of a run against the mocks, with the temporary data directory.</summary>
    public Dictionary<string, string?> Variables(params (string Name, string? Value)[] more)
    {
        var variables = new Dictionary<string, string?>
        {
            ["PARLAMENT_MCP_URL"] = Parlament.Endpoint(Set).ToString(),
            ["PERRON_MCP_URL"] = Perron.Endpoint(Set).ToString(),
            ["WEIBEL_DATA_DIR"] = Data.FullName,
        };
        foreach (var (name, value) in more)
        {
            variables[name] = value;
        }

        return variables;
    }

    public WeibelConfiguration Configuration(params (string Name, string? Value)[] more) => WeibelConfiguration.Load(TestConfiguration.From(Variables(more)));

    /// <summary>The HTTP client of the mock that serves a server definition.</summary>
    public HttpClient Http(McpServerDefinition server) => (server.Id == "parlament" ? Parlament : Perron).CreateClient();

    public async Task<(McpToolSource Parlament, McpToolSource Perron)> ConnectAsync(WeibelConfiguration configuration, CancellationToken cancellationToken)
    {
        var settings = configuration.McpSettings;
        var parlament = await McpToolSource.ConnectAsync(settings.Parlament, settings.Timeout, null, Http(settings.Parlament), cancellationToken);
        var perron = await McpToolSource.ConnectAsync(settings.Perron, settings.Timeout, null, Http(settings.Perron), cancellationToken);
        return (parlament, perron);
    }

    private static ChatResponse Json(object value) => FakeChatClient.Text(JsonSerializer.Serialize(value));

    public static FakeChatClient Research() => new(
        FakeChatClient.ToolCall("search_debates", new Dictionary<string, object?> { ["query"] = "Ausbau der Bahninfrastruktur", ["council"] = "NR", ["limit"] = 10 }),
        Json(new { findings = new[] { new { claim = Sentence, source_ids = new[] { Source } } }, gaps = Array.Empty<string>() }));

    public static FakeChatClient Travel()
    {
        static object Tram(string departure, string arrival) => new
        {
            departure = $"2026-12-08T{departure}",
            arrival = $"2026-12-08T{arrival}",
            from = "Muri bei Bern",
            to = "Bern",
            transfers = 0,
            legs = new[] { new { kind = "ride", line = "T 6", from = "Muri bei Bern", departure = $"2026-12-08T{departure}", departure_platform = "A", to = "Bern, Bahnhof", arrival = $"2026-12-08T{arrival}", arrival_platform = "C" } },
        };
        return new(
            FakeChatClient.ToolCall("plan_trip", new Dictionary<string, object?> { ["from"] = "Muri bei Bern", ["to"] = "Bern", ["datetime"] = "2026-12-08T09:30", ["time_is"] = "arrival" }),
            Json(new { recommended = Tram("09:16", "09:29"), alternative = Tram("09:06", "09:19"), notes = Array.Empty<string>() }));
    }

    /// <summary>An author answer with one sentence in «Positionen im Rat».</summary>
    public static ChatResponse Draft(string sentence = Sentence) =>
        Json(new { about = Array.Empty<object>(), status = Array.Empty<object>(), positions = new[] { new { sentences = new[] { new { text = sentence, sources = new[] { Source } } } } }, open_points = Array.Empty<object>() });

    public static FakeChatClient Author(params ChatResponse[] drafts) => new(drafts.Length == 0 ? [Draft()] : drafts);

    public static FakeChatClient Reviewer() => new(Json(new { issues = Array.Empty<object>() }));

    public static AgentBackends Backends(FakeChatClient? author = null, FakeChatClient? reviewer = null) =>
        new(Research(), Travel(), author ?? Author(), reviewer ?? Reviewer());

    public async ValueTask DisposeAsync()
    {
        await Parlament.DisposeAsync();
        await Perron.DisposeAsync();
        try
        {
            Data.Delete(recursive: true);
        }
        catch (IOException)
        {
            // A checkpoint file may still be open on Windows; the temporary directory is cleaned up later.
        }
    }
}

/// <summary>Answers the approval from a list, then lets the run wait; records every request.</summary>
internal sealed class ScriptedPrompt(params ApprovalChoice[] choices) : IApprovalPrompt
{
    private readonly Queue<ApprovalChoice> choices = new(choices);

    public List<ApprovalRequest> Requests { get; } = [];

    public ValueTask<ApprovalChoice> AskAsync(string runId, ApprovalRequest request, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        return ValueTask.FromResult(choices.TryDequeue(out var choice) ? choice : ApprovalChoice.Later);
    }
}
