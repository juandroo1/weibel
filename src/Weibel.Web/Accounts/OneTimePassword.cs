using System.Security.Cryptography;

namespace Weibel.Web.Accounts;

/// <summary>
/// The one-time password of a new account or after a forgotten password (AK-2.2, AK-2.4; plan.md, section 3): 20
/// characters without characters that look alike, in groups of four; the dashes belong to it.
/// </summary>
public static class OneTimePassword
{
    public const int Length = 20;

    public static string Create()
    {
        var characters = RandomNumberGenerator.GetString(SetupCode.Alphabet, Length);
        return string.Join('-', characters.Chunk(4).Select(group => new string(group)));
    }
}
