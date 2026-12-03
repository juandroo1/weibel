using System.Text.Json.Nodes;

using Weibel.Core;
using Weibel.Mocks.Replay;
using Weibel.Tests.Shared;

using static Weibel.Tests.Shared.Recordings;

namespace Weibel.Mocks.Tests;

/// <summary>Fixture sets under tests/fixtures/sets: base sets, behaviour per server, validation.</summary>
public class FixtureSetsTests
{
    [Fact]
    public void Own_calls_come_before_the_base_set_and_behaviour_is_per_server()
    {
        using var fixtures = new FixtureDirectory()
            .Set("basis", server: "perron", calls: Call("find_stops", new JsonObject { ["query"] = "Bern" }, Text("base")))
            .Set("abgeleitet", new JsonObject { ["base"] = "basis", ["parlament"] = new JsonObject { ["behavior"] = "timeout", ["delay_seconds"] = 5 } },
                "perron", Call("find_stops", new JsonObject { ["query"] = "Bern" }, Text("own")));

        Assert.True(FixtureSets.Load(fixtures.Root.FullName, "perron").TryGet("abgeleitet", out var perron));
        Assert.True(FixtureSets.Load(fixtures.Root.FullName, "parlament").TryGet("abgeleitet", out var parlament));

        Assert.Equal(["own", "base"], perron.Calls.Select(call => TextOf(call.Result)));
        Assert.Equal(1, perron.OwnCalls);
        Assert.Equal(ServerBehavior.Normal, perron.Setup.Behavior);
        Assert.Equal(new ServerSetup(ServerBehavior.Timeout, 5), parlament.Setup);
    }

    [Theory]
    [InlineData("""{"base":"fehlt"}""", "Basis 'fehlt' gibt es nicht")]
    [InlineData("""{"base":"kaputt"}""", "Zyklus")]
    [InlineData("""{"perron":{"behavior":"slow"}}""", "Fixture-Set ist ungültig")]
    [InlineData("""{"unbekannt":1}""", "Fixture-Set ist ungültig")]
    public void Invalid_sets_stop_the_start(string definition, string message)
    {
        using var fixtures = new FixtureDirectory().Set("kaputt", JsonNode.Parse(definition)!.AsObject());

        var exception = Assert.Throws<WeibelConfigurationException>(() => FixtureSets.Load(fixtures.Root.FullName, "perron"));

        Assert.Contains(message, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Invalid_set_names_and_recordings_are_rejected()
    {
        using var badName = new FixtureDirectory().Set("Gross_Schreibung");
        using var badLine = new FixtureDirectory().Set("set");
        Directory.CreateDirectory(badLine.Path("sets", "set", "perron"));
        File.WriteAllText(badLine.Path("sets", "set", "perron", "calls.jsonl"), "{ kaputt");

        Assert.Contains("Kleinbuchstaben", Assert.Throws<WeibelConfigurationException>(() => FixtureSets.Load(badName.Root.FullName, "perron")).Message, StringComparison.Ordinal);
        Assert.Contains("Zeile 1", Assert.Throws<WeibelConfigurationException>(() => FixtureSets.Load(badLine.Root.FullName, "perron")).Message, StringComparison.Ordinal);
    }

    public static TheoryData<string> Servers => [.. MockFixture.KnownServers];

    [Theory]
    [MemberData(nameof(Servers))]
    public void Every_set_in_the_repository_loads(string server)
    {
        var sets = FixtureSets.Load(MockServer.FixturesDirectory, server);

        Assert.Contains("bahninfrastruktur", sets.Names);
        Assert.All(sets.Names, name => Assert.True(File.Exists(Path.Combine(MockServer.FixturesDirectory, "sets", name, "set.json")), $"{name} ohne set.json (Beschreibung)"));
    }
}
