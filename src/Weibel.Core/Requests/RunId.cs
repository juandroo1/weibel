using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace Weibel.Core.Requests;

/// <summary>
/// Identifies a run (AK-1.3): start time in Zurich plus four random hex digits, e.g. <c>20270302-094512-7f3a</c>.
/// Sortable by start, readable, and safe as a directory name.
/// </summary>
public sealed partial record RunId
{
    private RunId(string value) => Value = value;

    public string Value { get; }

    public static RunId New(TimeProvider clock)
    {
        var start = SwissTime.Now(clock).ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        return new RunId($"{start}-{RandomNumberGenerator.GetHexString(4, lowercase: true)}");
    }

    /// <summary>Accepts only the format of <see cref="New"/>; anything else (e.g. a path) is rejected.</summary>
    public static bool TryParse([NotNullWhen(true)] string? value, [NotNullWhen(true)] out RunId? runId)
    {
        runId = value is not null && Format().IsMatch(value) ? new RunId(value) : null;
        return runId is not null;
    }

    public override string ToString() => Value;

    [GeneratedRegex(@"^\d{8}-\d{6}-[0-9a-f]{4}\z")]
    private static partial Regex Format();
}
