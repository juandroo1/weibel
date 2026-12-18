using System.Security.Cryptography;
using System.Text;

namespace Weibel.Web.Accounts;

/// <summary>
/// The code of the first setup (decision log of spec 004, task 0.3): created at start while no account exists,
/// written to the log, gone after the first account. Instead of a limit to 127.0.0.1, which a container never sees.
/// </summary>
public sealed class SetupCode
{
    /// <summary>Without characters that look alike (0/O, 1/I/L).</summary>
    public const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    public const int Length = 12;

    private readonly Lock gate = new();
    private string? current;

    /// <summary>One setup at a time: the second request sees the account of the first (plan.md, section 3).</summary>
    public SemaphoreSlim Setup { get; } = new(1, 1);

    /// <summary>The code in groups of four, e.g. <c>K7QM-4XPA-9TRE</c>; null once an account exists.</summary>
    public string? Current
    {
        get
        {
            lock (gate)
            {
                return current is null ? null : $"{current[..4]}-{current[4..8]}-{current[8..]}";
            }
        }
    }

    public string Create()
    {
        lock (gate)
        {
            current = RandomNumberGenerator.GetString(Alphabet, Length);
        }

        return Current!;
    }

    public void Clear()
    {
        lock (gate)
        {
            current = null;
        }
    }

    /// <summary>Ignores case, spaces and dashes; compared in constant time.</summary>
    public bool Matches(string? input)
    {
        string? expected;
        lock (gate)
        {
            expected = current;
        }

        if (expected is null || input is null)
        {
            return false;
        }

        var given = new string([.. input.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant)]);
        return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(given), Encoding.ASCII.GetBytes(expected));
    }
}
