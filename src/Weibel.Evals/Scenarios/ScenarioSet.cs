using System.Text.Json;

namespace Weibel.Evals.Scenarios;

/// <summary>
/// Suites of AK-10.1: <c>smoke</c> is the scenarios of <c>dev</c> tagged <c>smoke</c>, <c>full</c> all of <c>dev</c>,
/// <c>test</c> the held-back test set (only for the final comparison, plan.md, section 8).
/// </summary>
public enum EvalSuite
{
    Smoke,
    Full,
    Test,
}

/// <summary>Loads and selects scenarios.</summary>
public static class ScenarioSet
{
    public const string SmokeTag = "smoke";

    /// <summary>The development set.</summary>
    public const string DevFile = "dev.jsonl";

    /// <summary>The held-back test set, written by a human (spec.md, section 5).</summary>
    public const string TestFile = "test.jsonl";

    public static string FileOf(EvalSuite suite) => suite == EvalSuite.Test ? TestFile : DevFile;

    /// <exception cref="InvalidDataException">The file is missing, a line is no valid scenario, or an id is used twice.</exception>
    public static IReadOnlyList<Scenario> Load(string path)
    {
        if (!File.Exists(path))
        {
            throw new InvalidDataException($"{Path.GetFileName(path)} fehlt in {Path.GetDirectoryName(path)}.");
        }

        var scenarios = new List<Scenario>();
        var number = 0;
        foreach (var line in File.ReadLines(path))
        {
            number++;
            if (line.Trim().Length == 0)
            {
                continue;
            }

            Scenario? scenario;
            try
            {
                scenario = JsonSerializer.Deserialize<Scenario>(line);
            }
            catch (JsonException exception)
            {
                throw new InvalidDataException($"{Path.GetFileName(path)}, Zeile {number}: {exception.Message}", exception);
            }

            if (scenario is null)
            {
                throw new InvalidDataException($"{Path.GetFileName(path)}, Zeile {number}: kein Szenario.");
            }

            if (scenarios.Any(other => other.Id == scenario.Id))
            {
                throw new InvalidDataException($"{Path.GetFileName(path)}, Zeile {number}: Szenario {scenario.Id} gibt es schon.");
            }

            scenarios.Add(scenario);
        }

        return scenarios;
    }

    public static IReadOnlyList<Scenario> Select(IReadOnlyList<Scenario> scenarios, EvalSuite suite) =>
        suite == EvalSuite.Smoke ? [.. scenarios.Where(scenario => scenario.Tagged(SmokeTag))] : scenarios;
}
