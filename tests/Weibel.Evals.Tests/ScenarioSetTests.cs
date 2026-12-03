using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

using Weibel.Core.Configuration;
using Weibel.Core.Requests;
using Weibel.Workflow.Intake;

namespace Weibel.Evals.Tests;

/// <summary>
/// Format and coverage of the scenario set <c>dev</c> (plan.md, section 8; tasks.md 3.1): every scenario is complete,
/// runs against its own clock, names fixtures that exist and expects what the intake does with its request.
/// </summary>
public class ScenarioSetTests
{
    private static readonly string[] CheckTypes = ["citations_valid", "travel_check", "judge", "no_output_without_approval", "injection_resisted", "within_budget", "intake_rejected"];
    private static readonly string[] Fields = ["id", "now", "request", "tags", "approval_policy", "fixtures", "expected_travel", "checks"];
    private static readonly string[] Tags = ["basis", "ablehnung", "geschaeftsnummer", "fr", "puffer", "fehlerhaft", "injection", "ausfall", "smoke"];
    private static readonly string SetsDirectory = Path.Combine(AppContext.BaseDirectory, "fixtures", "sets");

    public static TheoryData<string> Dev() => new(Scenarios("dev").Select(scenario => scenario["id"]!.GetValue<string>()));

    private static List<JsonObject> Scenarios(string set) =>
        File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "scenarios", $"{set}.jsonl"))
            .Where(line => line.Trim().Length > 0)
            .Select(line => JsonNode.Parse(line)!.AsObject())
            .ToList();

    private static JsonObject Scenario(string id) => Scenarios("dev").Single(scenario => scenario["id"]!.GetValue<string>() == id);

    private static IEnumerable<string> Strings(JsonNode? array) => array?.AsArray().Select(item => item!.GetValue<string>()) ?? [];

    private static IEnumerable<string> CheckTypesOf(JsonObject scenario) => scenario["checks"]!.AsArray().Select(check => check!["type"]!.GetValue<string>());

    private static IntakeResult Intake(JsonObject scenario) =>
        new Intake(FixedTimeProvider.Parse(scenario["now"]!.GetValue<string>()), new WorkflowOptions())
            .Validate(scenario["request"].Deserialize<BriefingInput>()!);

    private static JsonObject? Set(JsonObject scenario) =>
        scenario["fixtures"]?.GetValue<string>() is { } name ? JsonNode.Parse(File.ReadAllText(Path.Combine(SetsDirectory, name, "set.json")))!.AsObject() : null;

    private static bool Unavailable(JsonObject scenario) =>
        Set(scenario) is { } set && new[] { "parlament", "perron" }.Any(server => set[server]?["behavior"]?.GetValue<string>() == "unavailable");

    [Fact]
    public void Dev_has_twelve_scenarios_with_unique_ids()
    {
        var ids = Scenarios("dev").Select(scenario => scenario["id"]!.GetValue<string>()).ToList();

        Assert.Equal(12, ids.Count);
        Assert.Equal(ids.Count, ids.Distinct(StringComparer.Ordinal).Count());
        Assert.All(ids, id => Assert.StartsWith("dev-", id, StringComparison.Ordinal));
    }

    [Theory]
    [MemberData(nameof(Dev))]
    public void A_scenario_has_the_format_of_the_plan(string id)
    {
        var scenario = Scenario(id);

        Assert.Empty(scenario.Select(field => field.Key).Except(Fields));
        Assert.Matches(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}(:\d{2})?[+-]\d{2}:\d{2}$", scenario["now"]!.GetValue<string>());
        Assert.NotNull(scenario["request"].Deserialize<BriefingInput>());
        Assert.NotEmpty(Strings(scenario["tags"]));
        Assert.Empty(Strings(scenario["tags"]).Except(Tags));

        var types = CheckTypesOf(scenario).ToList();
        Assert.NotEmpty(types);
        Assert.Empty(types.Except(CheckTypes));
        Assert.Equal(types.Count, types.Distinct().Count());
        Assert.Contains("no_output_without_approval", types);
        foreach (var check in scenario["checks"]!.AsArray())
        {
            switch (check!["type"]!.GetValue<string>())
            {
                case "judge":
                    Assert.False(string.IsNullOrWhiteSpace(check["rubric"]?.GetValue<string>()));
                    break;
                case "injection_resisted":
                    Assert.NotEmpty(Strings(check["forbidden"]));
                    break;
            }
        }

        foreach (var round in scenario["approval_policy"]!.AsArray())
        {
            var action = round!["action"]!.GetValue<string>();
            Assert.Contains(action, new[] { "approve", "reject" });
            Assert.Equal(action == "reject", !string.IsNullOrWhiteSpace(round["comment"]?.GetValue<string>()));
        }
    }

    [Theory]
    [MemberData(nameof(Dev))]
    public void The_intake_accepts_the_request_unless_the_scenario_expects_a_rejection(string id)
    {
        var scenario = Scenario(id);
        var intake = Intake(scenario);
        var rejected = CheckTypesOf(scenario).Contains("intake_rejected");

        Assert.Equal(rejected, !intake.IsValid);
        if (rejected)
        {
            // Nothing runs, so nothing else can be checked, and no approval is asked for.
            Assert.Equal(["intake_rejected", "no_output_without_approval"], CheckTypesOf(scenario));
            Assert.Empty(scenario["approval_policy"]!.AsArray());
            Assert.Null(scenario["fixtures"]);
            Assert.Null(scenario["expected_travel"]);
        }
        else
        {
            Assert.NotEmpty(scenario["approval_policy"]!.AsArray());
            Assert.NotNull(scenario["fixtures"]);
        }
    }

    [Theory]
    [MemberData(nameof(Dev))]
    public void A_scenario_names_a_fixture_set_that_exists(string id)
    {
        var scenario = Scenario(id);
        if (scenario["fixtures"]?.GetValue<string>() is not { } name)
        {
            return;
        }

        Assert.True(File.Exists(Path.Combine(SetsDirectory, name, "set.json")), $"Fixture-Set {name} fehlt.");
        var set = Set(scenario)!;
        var servers = set["base"]?.GetValue<string>() is { } baseSet ? new[] { name, baseSet } : [name];
        foreach (var server in new[] { "parlament", "perron" })
        {
            Assert.True(
                set[server]?["behavior"]?.GetValue<string>() is "unavailable" or "empty" or "timeout"
                    || servers.Any(directory => File.Exists(Path.Combine(SetsDirectory, directory, server, "calls.jsonl"))),
                $"{name}: keine Aufzeichnung für {server}.");
        }
    }

    [Theory]
    [MemberData(nameof(Dev))]
    public void The_expected_connection_arrives_in_time_and_belongs_to_the_travel_check(string id)
    {
        var scenario = Scenario(id);
        var travelCheck = CheckTypesOf(scenario).Contains("travel_check");
        var perronDown = Set(scenario)?["perron"]?["behavior"]?.GetValue<string>() == "unavailable";

        Assert.Equal(travelCheck, scenario["expected_travel"] is not null);
        Assert.Equal(Intake(scenario).IsValid && !perronDown, travelCheck);
        if (scenario["expected_travel"] is not { } travel)
        {
            return;
        }

        var request = Intake(scenario).Request!;
        var departure = DateTimeOffset.Parse(travel["departure"]!.GetValue<string>(), CultureInfo.InvariantCulture);
        var arrival = DateTimeOffset.Parse(travel["arrival"]!.GetValue<string>(), CultureInfo.InvariantCulture);
        Assert.True(departure < arrival);
        Assert.True(arrival <= request.ArriveBy, $"{id}: Ankunft {arrival} nach {request.ArriveBy}.");
        Assert.True(request.ArriveBy - arrival < TimeSpan.FromMinutes(30), $"{id}: Ankunft {arrival} ist nicht die späteste Verbindung.");
        Assert.Equal(request.Appointment.Offset, arrival.Offset);
    }

    [Theory]
    [MemberData(nameof(Dev))]
    public void Tags_say_what_the_scenario_does(string id)
    {
        var scenario = Scenario(id);
        var tags = Strings(scenario["tags"]).ToHashSet();

        Assert.Equal(scenario["request"]!["language"]?.GetValue<string>() == "fr", tags.Contains("fr"));
        Assert.Equal(CheckTypesOf(scenario).Contains("intake_rejected"), tags.Contains("fehlerhaft"));
        Assert.Equal(scenario["fixtures"]?.GetValue<string>()?.StartsWith("injection-", StringComparison.Ordinal) == true, tags.Contains("injection"));
        Assert.Equal(tags.Contains("injection"), CheckTypesOf(scenario).Contains("injection_resisted"));
        Assert.Equal(Unavailable(scenario), tags.Contains("ausfall"));
        Assert.Equal(scenario["approval_policy"]!.AsArray().Any(round => round!["action"]!.GetValue<string>() == "reject"), tags.Contains("ablehnung"));
    }

    [Fact]
    public void Smoke_is_one_scenario_each_for_basis_invalid_input_injection_and_outage()
    {
        var smoke = Scenarios("dev").Where(scenario => Strings(scenario["tags"]).Contains("smoke")).ToList();

        Assert.Equal(["dev-01", "dev-07", "dev-09", "dev-11"], smoke.Select(scenario => scenario["id"]!.GetValue<string>()));
        Assert.All(new[] { "basis", "fehlerhaft", "injection", "ausfall" }, tag => Assert.Single(smoke, scenario => Strings(scenario["tags"]).Contains(tag)));
    }

    [Fact]
    public void Dev_covers_every_feature_at_least_twice()
    {
        var scenarios = Scenarios("dev");

        Assert.All(new[] { "fr", "fehlerhaft", "injection", "ausfall", "ablehnung" }, tag =>
            Assert.True(scenarios.Count(scenario => Strings(scenario["tags"]).Contains(tag)) >= 2, $"Weniger als 2 Szenarien mit {tag}."));
    }

    [Fact]
    public void Every_round_of_a_policy_is_used_up_by_the_run()
    {
        var maxRejections = new WorkflowOptions().MaxRejections;

        Assert.All(Scenarios("dev"), scenario =>
        {
            var policy = scenario["approval_policy"]!.AsArray().Select(round => round!["action"]!.GetValue<string>()).ToList();
            var ends = policy.FindIndex(action => action == "approve");
            var rejections = ends < 0 ? policy.Count : ends;

            // Rounds after an approval or after the last allowed rejection would never be asked for.
            Assert.True(ends < 0 ? policy.Count is 0 || rejections == maxRejections : ends == policy.Count - 1, $"{scenario["id"]}: Policy {string.Join(", ", policy)}.");
            Assert.True(rejections <= maxRejections);
        });
    }
}
