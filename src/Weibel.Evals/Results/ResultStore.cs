using System.Text.Json;

namespace Weibel.Evals.Results;

/// <summary>
/// <c>evals/results/&lt;suite&gt;-&lt;mode&gt;-&lt;variant&gt;/&lt;id&gt;/</c> (AK-10.2): <c>results.json</c>, <c>summary.md</c>
/// and per run the last version shown (<c>briefings/</c>). The previous eval run is the newest other directory there.
/// </summary>
public sealed class ResultStore(string resultsDirectory)
{
    public const string ResultsFile = "results.json";
    public const string SummaryFile = "summary.md";
    public const string BriefingsDirectory = "briefings";

    public static string Series(string suite, string mode, string variant) => $"{suite}-{mode}-{variant}";

    public string SeriesDirectory(string series) => Path.Combine(resultsDirectory, series);

    /// <summary>The newest eval run of a series, other than <paramref name="except"/>.</summary>
    public EvalResults? Previous(string series, string? except = null)
    {
        var directory = new DirectoryInfo(SeriesDirectory(series));
        if (!directory.Exists)
        {
            return null;
        }

        var latest = directory.EnumerateDirectories()
            .Where(run => run.Name != except && File.Exists(Path.Combine(run.FullName, ResultsFile)))
            .OrderByDescending(run => run.Name, StringComparer.Ordinal)
            .FirstOrDefault();
        return latest is null ? null : Load(Path.Combine(latest.FullName, ResultsFile));
    }

    /// <summary>Writes <c>report-&lt;suite&gt;-&lt;mode&gt;.md</c> next to the series and returns its path.</summary>
    public string WriteReport(string suite, string mode, string markdown)
    {
        ArgumentNullException.ThrowIfNull(markdown);
        Directory.CreateDirectory(resultsDirectory);
        var path = Path.Combine(resultsDirectory, $"report-{suite}-{mode}.md");
        File.WriteAllText(path, markdown.ReplaceLineEndings("\n"));
        return path;
    }

    public static EvalResults? Load(string path) => JsonSerializer.Deserialize<EvalResults>(File.ReadAllText(path), EvalResults.Json);

    /// <summary>Writes an eval run; <paramref name="briefings"/> maps «scenario#repetition» to the Markdown last shown.</summary>
    public string Write(EvalResults results, IReadOnlyDictionary<string, string> briefings)
    {
        ArgumentNullException.ThrowIfNull(results);
        ArgumentNullException.ThrowIfNull(briefings);
        var directory = Directory.CreateDirectory(Path.Combine(SeriesDirectory(Series(results.Suite, results.Mode, results.Variant)), results.Id));
        File.WriteAllText(Path.Combine(directory.FullName, ResultsFile), JsonSerializer.Serialize(results, EvalResults.Json).ReplaceLineEndings("\n") + "\n");
        File.WriteAllText(Path.Combine(directory.FullName, SummaryFile), SummaryMarkdown.Render(results));
        if (briefings.Count > 0)
        {
            var folder = Directory.CreateDirectory(Path.Combine(directory.FullName, BriefingsDirectory));
            foreach (var (name, markdown) in briefings)
            {
                File.WriteAllText(Path.Combine(folder.FullName, $"{name}.md"), markdown.ReplaceLineEndings("\n"));
            }
        }

        return directory.FullName;
    }
}
