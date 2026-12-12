using System.Security.Cryptography;

namespace Crypton.PhishSim.Core;

/// <summary>Kişiye özel, tahmin edilemez opak jetonlar. URL'de yalnızca jeton bulunur; isim/e-posta geçmez.</summary>
public static class Tokens
{
    /// <summary>24 baytlık (192 bit) güvenli rastgele jeton, URL-güvenli base64.</summary>
    public static string New()
    {
        Span<byte> buf = stackalloc byte[24];
        RandomNumberGenerator.Fill(buf);
        return Convert.ToBase64String(buf).Replace('+', '-').Replace('/', '_').TrimEnd('=');
    }

    /// <summary>Jeton biçimi doğrulaması: yalnızca URL-güvenli base64 karakterleri, makul uzunluk.</summary>
    public static bool IsValid(string? token) =>
        !string.IsNullOrEmpty(token) &&
        token.Length is >= 16 and <= 64 &&
        token.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');
}
