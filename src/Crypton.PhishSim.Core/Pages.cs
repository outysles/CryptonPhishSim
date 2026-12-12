using System.Net;

namespace Crypton.PhishSim.Core;

/// <summary>Yerel sunucunun servis ettiği sayfalar: takip pikseli, sahte giriş formu, eğitim sayfası.</summary>
public static class Pages
{
    private static string E(string? s) => WebUtility.HtmlEncode(s ?? "");

    /// <summary>1x1 saydam PNG (takip pikseli).</summary>
    public static byte[] PixelPng { get; } = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+M8AAAMBAQDJ/pLvAAAAAElFTkSuQmCC");

    private const string Style =
        "body{font-family:Segoe UI,Arial,sans-serif;background:#f3f3f3;margin:0;color:#1a1a1a}" +
        ".box{max-width:400px;margin:64px auto;background:#fff;border-radius:8px;box-shadow:0 2px 16px rgba(0,0,0,.12);padding:32px}" +
        ".brand{font-size:20px;font-weight:600;margin-bottom:24px}label{display:block;font-size:13px;margin:12px 0 4px}" +
        "input{width:100%;box-sizing:border-box;padding:10px;border:1px solid #ccc;border-radius:4px;font-size:14px}" +
        "button{margin-top:20px;width:100%;padding:11px;background:#0067b8;color:#fff;border:0;border-radius:4px;font-size:15px;cursor:pointer}" +
        ".edu{max-width:640px;margin:48px auto;background:#fff;border-radius:8px;padding:36px;line-height:1.6}" +
        ".edu h1{color:#107c10}.flag{background:#fff4f4;border-left:4px solid #d13438;padding:8px 12px;margin:8px 0;border-radius:4px}" +
        ".banner{background:#fff4ce;border:1px solid #f2c94c;padding:10px 14px;border-radius:6px;font-size:13px}";

    /// <summary>Sahte giriş formu. Hangi alanların gösterileceği şablona göre; action /s/{token}'a POST eder.
    /// Girilen hiçbir değer sunucuda saklanmaz — yalnızca gönderim olayı (jeton) kaydedilir.</summary>
    public static string FakeLogin(Template t, string token, string baseUrl)
    {
        var brand = string.IsNullOrWhiteSpace(t.FakePageBrand) ? "Kurumsal Giriş" : t.FakePageBrand;
        var title = string.IsNullOrWhiteSpace(t.FakePageTitle) ? brand : t.FakePageTitle;
        var fields = "";
        if (t.ShowNameField) fields += "<label>Ad Soyad</label><input name=\"ad\" autocomplete=\"off\">";
        if (t.ShowEmailField) fields += "<label>E-posta</label><input name=\"eposta\" type=\"email\" autocomplete=\"off\">";
        if (t.ShowPasswordField) fields += "<label>Parola</label><input name=\"parola\" type=\"password\" autocomplete=\"off\">";
        return $"<!DOCTYPE html><html lang=\"tr\"><head><meta charset=\"utf-8\"><meta name=\"robots\" content=\"noindex\">" +
               $"<meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><title>{E(title)}</title>" +
               $"<style>{Style}</style></head><body><div class=\"box\"><div class=\"brand\">{E(brand)}</div>" +
               $"<form method=\"post\" action=\"{E(Links.Submit(baseUrl, token))}\" autocomplete=\"off\">{fields}" +
               "<button type=\"submit\">Giriş yap</button></form></div></body></html>";
    }

    /// <summary>Eğitim sayfası: "bu bir farkındalık testiydi" + kırmızı bayraklar + BT/İK iletişim + Mail Analyzer notu.</summary>
    public static string Education(Template t, AppSettings s)
    {
        var flags = t.RedFlags.Count == 0
            ? "<div class=\"flag\">Gönderen adresi, aciliyet dili ve bağlantı hedefi dikkatle incelenmeliydi.</div>"
            : string.Concat(t.RedFlags.Select(f => $"<div class=\"flag\">{E(f)}</div>"));
        return "<!DOCTYPE html><html lang=\"tr\"><head><meta charset=\"utf-8\">" +
               "<meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><title>Farkındalık Testi</title>" +
               $"<style>{Style}</style></head><body><div class=\"edu\">" +
               "<h1>Bu bir farkındalık testiydi</h1>" +
               "<p>Merak etmeyin — bu e-posta, kurumunuzun <b>yetkili iç güvenlik farkındalık çalışması</b> kapsamında " +
               "gönderilen <b>simüle edilmiş bir oltalama (phishing) testiydi</b>. Gerçek bir saldırı değildi ve " +
               "<b>girdiğiniz hiçbir bilgi kaydedilmedi veya iletilmedi.</b></p>" +
               "<h2>Bu e-postada şu ipuçları vardı</h2>" + flags +
               "<p class=\"banner\">Gerçek bir oltalama e-postasında bu işaretleri fark ettiğinizde, bağlantıya tıklamayın " +
               "ve e-postayı BT Güvenlik ekibine bildirin. (Crypton Mail Analyzer aracı, şüpheli e-postalardaki bu kırmızı " +
               "bayrakları ayrıntılı çözümler.)</p>" +
               $"<h2>İletişim</h2><p>Soru ve bildirimler için:<br>• {E(s.ItContact)}<br>• {E(s.HrContact)}</p>" +
               "<p style=\"color:#777;font-size:12px\">Teşekkürler — farkındalığınız kurumumuzun güvenliğini güçlendirir.</p>" +
               "</div></body></html>";
    }
}
