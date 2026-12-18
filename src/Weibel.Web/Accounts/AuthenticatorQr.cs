using System.Globalization;
using System.Text;

using QRCoder;

namespace Weibel.Web.Accounts;

/// <summary>
/// The QR code for an authenticator app (AK-8.1): <c>otpauth://totp/Weibel:&lt;e-mail&gt;?secret=…</c> as SVG in a
/// data address, without script and without System.Drawing (only the modules come from QRCoder).
/// </summary>
public static class AuthenticatorQr
{
    public const string Issuer = "Weibel";

    public static string Uri(string email, string key) =>
        $"otpauth://totp/{System.Uri.EscapeDataString(Issuer)}:{System.Uri.EscapeDataString(email)}?secret={key}&issuer={System.Uri.EscapeDataString(Issuer)}&digits=6";

    /// <summary>The key in groups of four for typing, in capitals like the recovery codes (spec 004, task 2.2).</summary>
    public static string Readable(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return string.Join(' ', key.ToUpperInvariant().Chunk(4).Select(group => new string(group)));
    }

    public static string Svg(string content)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(content, QRCodeGenerator.ECCLevel.M);
        var modules = data.ModuleMatrix;
        var size = modules.Count;
        var path = new StringBuilder();
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                if (modules[y][x])
                {
                    path.Append(CultureInfo.InvariantCulture, $"M{x} {y}h1v1h-1z");
                }
            }
        }

        return $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {size} {size}\" shape-rendering=\"crispEdges\"><rect width=\"{size}\" height=\"{size}\" fill=\"#ffffff\"/><path d=\"{path}\" fill=\"#000000\"/></svg>";
    }

    public static string DataUri(string content) => "data:image/svg+xml;base64," + Convert.ToBase64String(Encoding.UTF8.GetBytes(Svg(content)));
}
