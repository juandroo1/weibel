using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;

namespace Weibel.Web.Tests;

/// <summary>
/// A code as an authenticator app computes it (RFC 6238: HMAC-SHA1, 30 seconds, 6 digits) from the key in Base32,
/// so tests sign in with a second factor without a phone.
/// </summary>
internal static class Totp
{
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    public static string Code(string key, DateTimeOffset? at = null)
    {
        var counter = (at ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds() / 30;
        Span<byte> message = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(message, counter);
        var hash = HMACSHA1.HashData(FromBase32(key), message);
        var offset = hash[^1] & 0x0f;
        var binary = ((hash[offset] & 0x7f) << 24) | (hash[offset + 1] << 16) | (hash[offset + 2] << 8) | hash[offset + 3];
        return (binary % 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
    }

    /// <summary>A code that is wrong now: none of the codes around now, within the tolerance of identity.</summary>
    public static string Wrong(string key)
    {
        var now = DateTimeOffset.UtcNow;
        var near = Enumerable.Range(-3, 7).Select(step => Code(key, now.AddSeconds(step * 30))).ToHashSet();
        return Enumerable.Range(0, 10).Select(digit => new string((char)('0' + digit), 6)).First(code => !near.Contains(code));
    }

    private static byte[] FromBase32(string key)
    {
        var bits = 0;
        var value = 0;
        var bytes = new List<byte>();
        foreach (var character in key.ToUpperInvariant().Where(character => character is not (' ' or '=')))
        {
            value = (value << 5) | Alphabet.IndexOf(character, StringComparison.Ordinal);
            bits += 5;
            if (bits >= 8)
            {
                bytes.Add((byte)(value >> (bits - 8)));
                bits -= 8;
            }
        }

        return [.. bytes];
    }
}
