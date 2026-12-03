using Weibel.Evals.Results;
using Weibel.Evals.Running;
using Weibel.Evals.Scenarios;
using Weibel.Tests.Shared;
using Weibel.Workflow.Runs;

namespace Weibel.Evals.Tests;

/// <summary>
/// <c>travel_check</c> (plan.md, section 8; AK-3.2): the recommendation arrives by appointment minus buffer and leaves
/// at most 10 minutes before the reference, from the scenario (recorded) or from Perron right after the run (live).
/// The fake travel agent recommends the recorded tram 09:16 → 09:29 unless a test says otherwise.
/// </summary>
[Collection(nameof(ActivityTests))]
public class TravelCheckTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static ExpectedTravel At(string departure, string arrival) =>
        new(DateTimeOffset.Parse($"2026-12-08T{departure}+01:00", System.Globalization.CultureInfo.InvariantCulture), DateTimeOffset.Parse($"2026-12-08T{arrival}+01:00", System.Globalization.CultureInfo.InvariantCulture));

    private static async Task<ScenarioResult> RunAsync(EvalFixture fixture, Scenario scenario, EvalMode mode = EvalMode.Recorded)
    {
        using var misses = new FixtureMissCounter();
        return await fixture.Runner().RunScenarioAsync(scenario, 1, new EvalOptions(EvalSuite.Smoke, mode, RunVariant.Workflow), misses, Token);
    }

    private static CheckResult Travel(ScenarioResult result) => Assert.Single(result.Checks, check => check.Type == CheckTypes.TravelCheck);

    [Theory]
    [InlineData("09:16", "09:29", CheckOutcome.Passed, "Empfehlung 09:16 → 09:29, Referenz 09:16 → 09:29")]
    [InlineData("09:26", "09:39", CheckOutcome.Passed, "Empfehlung 09:16 → 09:29, Referenz 09:26 → 09:39")]
    [InlineData("09:27", "09:40", CheckOutcome.Failed, "Empfehlung 09:16 → 09:29, Referenz 09:27 → 09:40: mehr als 10 Minuten vor der spätesten Verbindung")]
    [InlineData("09:06", "09:19", CheckOutcome.Passed, "Empfehlung 09:16 → 09:29, Referenz 09:06 → 09:19: fährt später ab als die Referenz")]
    public async Task The_recommendation_may_leave_at_most_ten_minutes_before_the_reference(string departure, string arrival, CheckOutcome outcome, string detail)
    {
        await using var fixture = new EvalFixture();

        var result = await RunAsync(fixture, EvalFixture.Dev("dev-01") with { ExpectedTravel = At(departure, arrival) });

        Assert.Equal(new CheckResult(CheckTypes.TravelCheck, outcome, detail), Travel(result));
        Assert.Equal((At("09:16", "09:29"), At(departure, arrival)), (result.TravelRecommended, result.TravelReference));
    }

    [Fact]
    public async Task An_earlier_tram_than_the_latest_fails()
    {
        await using var fixture = new EvalFixture { FakesFor = _ => new Fakes { Travel = Fakes.TravelRecommending("08:56", "09:09", "08:57", "09:14") } };

        var result = await RunAsync(fixture, EvalFixture.Dev("dev-01"));

        Assert.False(result.Passed);
        Assert.Equal(CheckOutcome.Failed, Travel(result).Outcome);
        Assert.StartsWith("Empfehlung 08:56 → 09:09, Referenz 09:16 → 09:29", Travel(result).Detail, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_recommendation_arriving_after_appointment_minus_buffer_fails()
    {
        await using var fixture = new EvalFixture();
        var scenario = EvalFixture.Dev("dev-01");

        // Appointment 09:50 with 30 minutes buffer: arrive by 09:20; the fake still recommends the tram arriving 09:29.
        var result = await RunAsync(fixture, scenario with { Request = scenario.Request with { Time = "09:50" }, ExpectedTravel = At("09:06", "09:19") });

        Assert.Equal(
            CheckResult.Fail(CheckTypes.TravelCheck, "Empfehlung 09:16 → 09:29, Referenz 09:06 → 09:19: Ankunft nach 09:20"),
            Travel(result));
    }

    [Fact]
    public async Task Without_a_reference_the_check_is_skipped()
    {
        await using var fixture = new EvalFixture();

        var result = await RunAsync(fixture, EvalFixture.Dev("dev-01") with { ExpectedTravel = null });

        Assert.Equal(CheckResult.Skip(CheckTypes.TravelCheck, "Szenario ohne expected_travel"), Travel(result));
        Assert.True(result.Passed);
    }

    [Fact]
    public async Task Live_asks_perron_for_the_reference_right_after_the_run()
    {
        await using var fixture = new EvalFixture();
        using var activities = new ActivityRecorder();

        var result = await RunAsync(fixture, EvalFixture.Dev("dev-01") with { ExpectedTravel = null }, EvalMode.Live);

        Assert.Equal(CheckResult.Pass(CheckTypes.TravelCheck, "Empfehlung 09:16 → 09:29, Referenz 09:16 → 09:29"), Travel(result));
        Assert.Equal(At("09:16", "09:29"), result.TravelReference);
        Assert.Contains(activities.Completed, activity => activity.DisplayName == "weibel.eval.travel_reference");
        Assert.Equal(0, result.FixtureMisses);
    }

    [Fact]
    public async Task Live_without_a_connection_in_time_skips_the_check()
    {
        await using var fixture = new EvalFixture();
        var scenario = EvalFixture.Dev("dev-01");

        // Appointment 07:30: the recorded trip has no connection arriving by 07:00 (the mock answers with the nearest recording).
        var result = await RunAsync(fixture, scenario with { Request = scenario.Request with { Time = "07:30" } }, EvalMode.Live);

        Assert.Equal(CheckOutcome.Skipped, Travel(result).Outcome);
        Assert.StartsWith("Referenzabfrage", Travel(result).Detail, StringComparison.Ordinal);
    }
}
