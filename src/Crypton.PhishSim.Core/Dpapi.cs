using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;

namespace Crypton.PhishSim.Core;

/// <summary>SMTP parolasını yalnızca mevcut Windows kullanıcısı için DPAPI ile şifreler. Düz metin diske yazılmaz.</summary>
[SupportedOSPlatform("windows")]
public static class Dpapi
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("CryptonPhishSim.Smtp.v1");

    public static string Protect(string plaintext)
    {
        if (string.IsNullOrEmpty(plaintext)) return "";
        var enc = ProtectedData.Protect(Encoding.UTF8.GetBytes(plaintext), Entropy, DataProtectionScope.CurrentUser);
        return Convert.ToBase64String(enc);
    }

    public static string Unprotect(string protectedBase64)
    {
        if (string.IsNullOrEmpty(protectedBase64)) return "";
        try
        {
            var dec = ProtectedData.Unprotect(Convert.FromBase64String(protectedBase64), Entropy, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(dec);
        }
        catch (CryptographicException) { return ""; }
        catch (FormatException) { return ""; }
    }
}
