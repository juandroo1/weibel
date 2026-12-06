using System.Text.RegularExpressions;

namespace Weibel.Architecture.Tests;

/// <summary>.env.example lists every setting from plan.md, section 7, and carries no secret.</summary>
public partial class EnvExampleTests
{
    private static Dictionary<string, string> Variables(string text) =>
        text.Split('\n')
            .Select(line => line.Trim())
            .Where(line => line.Length > 0 && !line.StartsWith('#'))
            .Select(line => line.Split('=', 2))
            .ToDictionary(parts => parts[0].Trim(), parts => parts.Length > 1 ? parts[1].Trim() : "", StringComparer.Ordinal);

    private static IEnumerable<string> PlannedVariables()
    {
        var plan = Repository.ReadText("specs/001-weibel/plan.md").ReplaceLineEndings("\n");
        var section = plan[plan.IndexOf("## 7. Konfiguration", StringComparison.Ordinal)..plan.IndexOf("## 8.", StringComparison.Ordinal)];
        var block = CodeBlock().Match(section).Groups[1].Value;

        return Variables(block).Keys;
    }

    [Fact]
    public void Lists_every_variable_from_the_plan()
    {
        var example = Variables(Repository.ReadText(".env.example").ReplaceLineEndings("\n"));
        var planned = PlannedVariables().ToList();

        Assert.NotEmpty(planned);
        Assert.Empty(planned.Except(example.Keys, StringComparer.Ordinal));
    }

    [Fact]
    public void Carries_no_api_key()
    {
        var example = Variables(Repository.ReadText(".env.example").ReplaceLineEndings("\n"));

        Assert.Equal("", example["ANTHROPIC_API_KEY"]);
        Assert.DoesNotContain(example.Values, value => value.StartsWith("sk-", StringComparison.Ordinal));
    }

    [Fact]
    public void Env_file_and_data_are_ignored_by_git()
    {
        var gitignore = Repository.ReadText(".gitignore").ReplaceLineEndings("\n").Split('\n');

        Assert.Contains(".env", gitignore);
        Assert.Contains("/data/", gitignore);
    }

    [Fact]
    public void Every_option_is_documented_and_every_variable_is_bound()
    {
        var bound = new[] { "src/Weibel.Core/Configuration/WeibelOptions.cs", "src/Weibel.Web/Hosting/WebOptions.cs" }
            .SelectMany(path => ConfigurationKey().Matches(Repository.ReadText(path)))
            .Select(match => match.Groups[1].Value)
            .ToList();
        var example = Variables(Repository.ReadText(".env.example").ReplaceLineEndings("\n")).Keys;

        Assert.NotEmpty(bound);
        Assert.Empty(bound.Except(example, StringComparer.Ordinal));
        Assert.Empty(example.Except(bound, StringComparer.Ordinal));
    }

    [GeneratedRegex(@"```\n(.*?)```", RegexOptions.Singleline)]
    private static partial Regex CodeBlock();

    [GeneratedRegex(@"\[ConfigurationKeyName\(""([A-Z_]+)""\)\]")]
    private static partial Regex ConfigurationKey();
}
