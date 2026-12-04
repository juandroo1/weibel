using System.Text.Json;

using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;

using Weibel.Core.Configuration;
using Weibel.Core.Requests;
using Weibel.Evals.Running;
using Weibel.Evals.Scenarios;
using Weibel.Tests.Shared;
using Weibel.Workflow.Runs;

namespace Weibel.Evals.Tests;

/// <summary>
/// The eval runner against the replay mocks in-process, with fake chat clients per scenario run: no cost. Scenarios
/// and results live in a temporary evals directory.
/// </summary>
internal sealed class EvalFixture : IAsyncDisposable
{
    public const string Source = "transcript:333119@de";
    public const string Sentence = "David Roth (S, NR) nannte die Schweiz am 26.02.2024 ein stolzes Eisenbahnland.";

    public MockServer Parlament { get; } = new("parlament");

    public MockServer Perron { get; } = new("perron");

    public DirectoryInfo Root { get; } = Directory.CreateTempSubdirectory("weibel-evals-");

    public string EvalsDirectory => Path.Combine(Root.FullName, "evals");

    /// <summary>Every set of fakes handed out, per scenario id, in order.</summary>
    public List<(string Scenario, Fakes Fakes)> Handed { get; } = [];

    /// <summary>Every judge handed out, in order; by default each finds every sentence supported and neutral.</summary>
    public List<FakeChatClient> Judges { get; } = [];

    /// <summary>Replaces the judge; it must never be the configured backend, so no test reaches a real model.</summary>
    public Func<FakeChatClient> JudgeFake { get; set; } = () => new(Fakes.Verdict(("S1", true, true)));

    /// <summary>Replaces the fakes of a scenario; by default every role answers like a good run on «Ausbau Bahninfrastruktur».</summary>
    public Func<Scenario, Fakes> FakesFor { get; set; } = _ => new Fakes();

    public EvalFixture()
    {
        var scenarios = Directory.CreateDirectory(Path.Combine(EvalsDirectory, "scenarios"));
        File.Copy(Path.Combine(AppContext.BaseDirectory, "scenarios", ScenarioSet.DevFile), Path.Combine(scenarios.FullName, ScenarioSet.DevFile));
    }

    /// <summary>The mocks with the set <c>bahninfrastruktur</c> stand in for the real servers of the mode <c>live</c>.</summary>
    public IConfiguration Configuration() => TestConfiguration.From(
        ("WEIBEL_DATA_DIR", Path.Combine(Root.FullName, "data")),
        ("WEIBEL_EVALS_DIR", EvalsDirectory),
        ("WEIBEL_EVAL_PARLAMENT_MOCK_URL", Parlament.Endpoint().ToString()),
        ("WEIBEL_EVAL_PERRON_MOCK_URL", Perron.Endpoint().ToString()),
        ("PARLAMENT_MCP_URL", Parlament.Endpoint("bahninfrastruktur").ToString()),
        ("PERRON_MCP_URL", Perron.Endpoint("bahninfrastruktur").ToString()));

    public WeibelConfiguration Weibel() => WeibelConfiguration.Load(Configuration());

    public EvalSettings Settings() => EvalSettings.Load(Configuration());

    public EvalServices Services(string now = "2026-12-03T22:00+01:00") => new()
    {
        McpHttp = server => (server.Id == "parlament" ? Parlament : Perron).CreateClient(),
        Backends = scenario =>
        {
            var fakes = FakesFor(scenario);
            Handed.Add((scenario.Id, fakes));
            return fakes.Backends;
        },
        JudgeBackend = () =>
        {
            var judge = JudgeFake();
            Judges.Add(judge);
            return judge;
        },
        StartTelemetry = _ => new NoTelemetry(),
        Clock = FixedTimeProvider.Parse(now),
    };

    public EvalRunner Runner() => new(Weibel(), Settings(), Services());

    public static Scenario Dev(string id) =>
        ScenarioSet.Load(Path.Combine(AppContext.BaseDirectory, "scenarios", ScenarioSet.DevFile)).Single(scenario => scenario.Id == id);

    public async ValueTask DisposeAsync()
    {
        await Parlament.DisposeAsync();
        await Perron.DisposeAsync();
        try
        {
            Root.Delete(recursive: true);
        }
        catch (IOException)
        {
            // A checkpoint file may still be open on Windows; the temporary directory is cleaned up later.
        }
    }

    private sealed class NoTelemetry : IDisposable
    {
        public void Dispose()
        {
        }
    }
}

/// <summary>Fake chat clients of every role, so no test ever reaches a real model.</summary>
internal sealed class Fakes
{
    public FakeChatClient Research { get; init; } = new(
        FakeChatClient.ToolCall("search_debates", new Dictionary<string, object?> { ["query"] = "Ausbau der Bahninfrastruktur", ["council"] = "NR", ["limit"] = 10 }),
        Json(new { findings = new[] { new { claim = EvalFixture.Sentence, source_ids = new[] { EvalFixture.Source } } }, gaps = Array.Empty<string>() }));

    public FakeChatClient Travel { get; init; } = TravelRecommending("09:16", "09:29", "09:06", "09:19");

    /// <summary>A travel agent that plans the recorded trip and recommends the given trams of that Perron result.</summary>
    public static FakeChatClient TravelRecommending(string departure, string arrival, string alternativeDeparture, string alternativeArrival) => new(
        FakeChatClient.ToolCall("plan_trip", new Dictionary<string, object?> { ["from"] = "Muri bei Bern", ["to"] = "Bern", ["datetime"] = "2026-12-08T09:30", ["time_is"] = "arrival" }),
        Json(new { recommended = Tram(departure, arrival), alternative = Tram(alternativeDeparture, alternativeArrival), notes = Array.Empty<string>() }));

    public FakeChatClient Author { get; init; } = new(Draft());

    public FakeChatClient Reviewer { get; init; } = new(Json(new { issues = Array.Empty<object>() }));

    public FakeChatClient Single { get; init; } = new(FakeChatClient.Text("{}"));

    public AgentBackends Backends => new(Research, Travel, Author, Reviewer, Single);

    public IEnumerable<FakeChatClient> All => [Research, Travel, Author, Reviewer, Single];

    public static ChatResponse Json(object value) => FakeChatClient.Text(JsonSerializer.Serialize(value));

    /// <summary>An answer of the judge: per sentence supported and neutral; on topic.</summary>
    public static ChatResponse Verdict(params (string Sentence, bool Supported, bool Neutral)[] sentences) =>
        Json(new
        {
            sentences = sentences.Select(sentence => new { sentence = sentence.Sentence, supported = sentence.Supported, neutral = sentence.Neutral, reason = sentence.Supported && sentence.Neutral ? "" : "Quelle sagt anderes." }).ToArray(),
            on_topic = true,
            topic_reason = "Behandelt den Bahnausbau.",
        });

    public static ChatResponse Draft(string sentence = EvalFixture.Sentence) =>
        Json(new { about = Array.Empty<object>(), status = Array.Empty<object>(), positions = new[] { new { sentences = new[] { new { text = sentence, sources = new[] { EvalFixture.Source } } } } }, open_points = Array.Empty<object>() });

    private static object Tram(string departure, string arrival) => new
    {
        departure = $"2026-12-08T{departure}",
        arrival = $"2026-12-08T{arrival}",
        from = "Muri bei Bern",
        to = "Bern",
        transfers = 0,
        legs = new[] { new { kind = "ride", line = "T 6", from = "Muri bei Bern", departure = $"2026-12-08T{departure}", departure_platform = "A", to = "Bern, Bahnhof", arrival = $"2026-12-08T{arrival}", arrival_platform = "C" } },
    };
}
