using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Net;
using System.Runtime.Versioning;

namespace Crypton.PhishSim.Core;

/// <summary>Yerel sunucunun servis ettiği sayfalar: takip pikseli, sahte giriş formu, eğitim sayfası.</summary>
public static class Pages
{
    private static string E(string? s) => WebUtility.HtmlEncode(s ?? "");

    /// <summary>1x1 saydam PNG (takip pikseli).</summary>
    public static byte[] PixelPng { get; } = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+M8AAAMBAQDJ/pLvAAAAAElFTkSuQmCC");

    /// <summary>Markalı e-posta başlık/logo bandı (PNG). Gerçek bir kurumsal e-posta başlığı görünümü verir.</summary>
    [SupportedOSPlatform("windows")]
    public static byte[] BrandBanner(string brand, string hexColor)
    {
        const int w = 600, h = 84;
        var color = ParseColor(hexColor, Color.FromArgb(0, 103, 184));
        using var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        // Degrade başlık bandı
        using (var brush = new LinearGradientBrush(new Rectangle(0, 0, w, h), color, Darken(color, 0.78f), 0f))
            g.FillRectangle(brush, 0, 0, w, h);

        // Yuvarlak baş harf rozeti
        var initials = Initials(brand);
        var badge = new Rectangle(24, 18, 48, 48);
        using (var bb = new SolidBrush(Color.FromArgb(60, 255, 255, 255)))
            g.FillEllipse(bb, badge);
        using (var pen = new Pen(Color.FromArgb(150, 255, 255, 255), 1.5f))
            g.DrawEllipse(pen, badge);
        using (var bf = new Font("Segoe UI", 16, FontStyle.Bold, GraphicsUnit.Pixel))
        using (var wbrush = new SolidBrush(Color.White))
        {
            var sz = g.MeasureString(initials, bf);
            g.DrawString(initials, bf, wbrush, badge.X + (badge.Width - sz.Width) / 2, badge.Y + (badge.Height - sz.Height) / 2);
        }

        // Marka adı
        using (var nf = new Font("Segoe UI Semibold", 22, FontStyle.Bold, GraphicsUnit.Pixel))
        using (var wbrush = new SolidBrush(Color.White))
            g.DrawString(brand, nf, wbrush, 88, 28);

        using var ms = new MemoryStream();
        bmp.Save(ms, ImageFormat.Png);
        return ms.ToArray();
    }

    private static string Initials(string brand)
    {
        var parts = brand.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return "•";
        if (parts.Length == 1)
            return (parts[0].Length >= 2 ? parts[0][..2] : parts[0]).ToUpperInvariant();
        return (parts[0][..1] + parts[1][..1]).ToUpperInvariant();
    }

    private static Color ParseColor(string hex, Color fallback)
    {
        try
        {
            hex = hex.TrimStart('#');
            if (hex.Length == 6)
                return Color.FromArgb(Convert.ToInt32(hex[..2], 16), Convert.ToInt32(hex.Substring(2, 2), 16), Convert.ToInt32(hex.Substring(4, 2), 16));
        }
        catch { }
        return fallback;
    }

    private static Color Darken(Color c, float f) => Color.FromArgb(c.A, (int)(c.R * f), (int)(c.G * f), (int)(c.B * f));

    private const string Style =
        "body{font-family:Segoe UI,Arial,sans-serif;background:#f3f3f3;margin:0;color:#1a1a1a}" +
        ".box{max-width:400px;margin:64px auto;background:#fff;border-radius:8px;box-shadow:0 2px 16px rgba(0,0,0,.12);padding:32px}" +
        ".brand{font-size:20px;font-weight:600;margin-bottom:24px}label{display:block;font-size:13px;margin:12px 0 4px}" +
        "input{width:100%;box-sizing:border-box;padding:10px;border:1px solid #ccc;border-radius:4px;font-size:14px}" +
        "button{margin-top:20px;width:100%;padding:11px;background:#0067b8;color:#fff;border:0;border-radius:4px;font-size:15px;cursor:pointer}" +
        ".edu{max-width:640px;margin:48px auto;background:#fff;border-radius:8px;padding:36px;line-height:1.6}" +
        ".edu h1{color:#107c10}.flag{background:#fff4f4;border-left:4px solid #d13438;padding:8px 12px;margin:8px 0;border-radius:4px}" +
        ".banner{background:#fff4ce;border:1px solid #f2c94c;padding:10px 14px;border-radius:6px;font-size:13px}";

    /// <summary>Markaya uygun, profesyonel sahte giriş portalı. action /s/{token}'a POST eder.
    /// Girilen hiçbir değer sunucuda saklanmaz — yalnızca gönderim olayı (jeton) kaydedilir.</summary>
    public static string FakeLogin(Template t, string token, string baseUrl)
    {
        var brand = string.IsNullOrWhiteSpace(t.FakePageBrand)
            ? (string.IsNullOrWhiteSpace(t.FromName) ? "Kurumsal Giriş" : t.FromName) : t.FakePageBrand;
        var title = string.IsNullOrWhiteSpace(t.FakePageTitle) ? brand + " — Oturum açın" : t.FakePageTitle;
        var color = string.IsNullOrWhiteSpace(t.BrandColor) ? "#0067b8" : t.BrandColor;

        var fields = "";
        if (t.ShowNameField)
            fields += "<label>Ad Soyad</label><input name=\"ad\" type=\"text\" autocomplete=\"off\" placeholder=\"Ad Soyad\">";
        if (t.ShowEmailField)
            fields += "<label>E-posta veya kullanıcı adı</label><input name=\"eposta\" type=\"text\" autocomplete=\"off\" placeholder=\"ornek@sirket.com\">";
        if (t.ShowPasswordField)
            fields += "<label>Parola</label><input name=\"parola\" type=\"password\" autocomplete=\"off\" placeholder=\"••••••••\">";

        // Logo: URL verilmişse görsel; yoksa baş harf rozeti + marka adı
        var brandMark = string.IsNullOrWhiteSpace(t.FakePageLogoUrl)
            ? $"<span class=\"badge\">{E(Initials(brand))}</span><span>{E(brand)}</span>"
            : $"<img src=\"{E(t.FakePageLogoUrl)}\" alt=\"{E(brand)}\" style=\"height:30px;display:block\">";
        var heading = string.IsNullOrWhiteSpace(t.FakePageHeading) ? "Oturum açın" : t.FakePageHeading;
        var subtitle = string.IsNullOrWhiteSpace(t.FakePageSubtitle) ? $"{brand} hesabınızla devam edin" : t.FakePageSubtitle;
        var buttonText = string.IsNullOrWhiteSpace(t.FakePageButtonText) ? "Giriş yap" : t.FakePageButtonText;

        var html = LoginTemplate
            .Replace("__COLOR__", color)
            .Replace("__BRANDMARK__", brandMark)
            .Replace("__BRAND__", E(brand))
            .Replace("__TITLE__", E(title))
            .Replace("__HEADING__", E(heading))
            .Replace("__SUBTITLE__", E(subtitle))
            .Replace("__BUTTON__", E(buttonText))
            .Replace("__FIELDS__", fields)
            .Replace("__ACTION__", E(Links.Submit(baseUrl, token)))
            .Replace("__YEAR__", DateTime.Now.Year.ToString());
        return html;
    }

    private const string LoginTemplate = """
<!DOCTYPE html>
<html lang="tr"><head><meta charset="utf-8"><meta name="robots" content="noindex">
<meta name="viewport" content="width=device-width,initial-scale=1"><title>__TITLE__</title>
<style>
*{box-sizing:border-box}
body{margin:0;font-family:'Segoe UI',Arial,sans-serif;color:#1b1b1b;background:#eef1f5;
 background-image:radial-gradient(1200px 500px at 50% -10%, __COLOR__22, transparent);
 min-height:100vh;display:flex;flex-direction:column}
.topbar{background:__COLOR__;color:#fff;padding:14px 24px;display:flex;align-items:center;gap:12px;font-size:18px;font-weight:600;
 box-shadow:0 2px 10px rgba(0,0,0,.08)}
.topbar .badge{width:34px;height:34px;border-radius:50%;background:rgba(255,255,255,.22);
 display:flex;align-items:center;justify-content:center;font-size:14px;font-weight:700}
.wrap{flex:1;display:flex;align-items:center;justify-content:center;padding:36px 20px}
.card{background:#fff;width:100%;max-width:410px;border-radius:12px;box-shadow:0 10px 40px rgba(20,30,50,.15);padding:38px 36px}
.card h1{font-size:23px;margin:0 0 6px;font-weight:600}
.card .sub{color:#6b7280;font-size:14px;margin:0 0 26px}
label{display:block;font-size:13px;font-weight:600;color:#3a3f46;margin:16px 0 6px}
input[type=text],input[type=password]{width:100%;padding:12px 14px;border:1px solid #cfd4db;border-radius:7px;font-size:15px;outline:none;transition:.15s}
input:focus{border-color:__COLOR__;box-shadow:0 0 0 3px __COLOR__22}
.row{display:flex;align-items:center;justify-content:space-between;margin-top:16px;font-size:13px}
.row label{margin:0;font-weight:400;color:#4b5563;display:flex;align-items:center;gap:7px}
.row a{color:__COLOR__;text-decoration:none}
.row a:hover{text-decoration:underline}
button{margin-top:24px;width:100%;padding:13px;background:__COLOR__;color:#fff;border:0;border-radius:7px;font-size:15px;font-weight:600;cursor:pointer;transition:.15s}
button:hover{filter:brightness(.94)}
.secure{display:flex;align-items:center;justify-content:center;gap:7px;color:#7b828c;font-size:12px;margin-top:22px}
.secure svg{width:13px;height:13px;fill:#7b828c}
.foot{text-align:center;color:#9aa0a6;font-size:12px;padding:22px}
</style></head>
<body>
<div class="topbar">__BRANDMARK__</div>
<div class="wrap">
  <div class="card">
    <h1>__HEADING__</h1>
    <div class="sub">__SUBTITLE__</div>
    <form method="post" action="__ACTION__" autocomplete="off">
      __FIELDS__
      <div class="row">
        <label><input type="checkbox" style="width:auto;margin:0"> Beni hatırla</label>
        <a href="#">Parolanızı mı unuttunuz?</a>
      </div>
      <button type="submit">__BUTTON__</button>
    </form>
    <div class="secure">
      <svg viewBox="0 0 24 24"><path d="M12 1 3 5v6c0 5 3.8 9.7 9 11 5.2-1.3 9-6 9-11V5l-9-4zm0 10.9h7c-.5 3.9-3.1 7.3-7 8.4V12H5V6.3l7-3.1V11.9z"/></svg>
      Bağlantı güvenli — bilgileriniz şifrelenir
    </div>
  </div>
</div>
<div class="foot">© __YEAR__ __BRAND__. Tüm hakları saklıdır. · Gizlilik · Yardım</div>
</body></html>
""";

    /// <summary>Form gönderildikten sonra gösterilen nötr/zararsız sayfa. Testi açık etmez; bilgilendirme e-postayla yapılır.</summary>
    public static string Submitted() =>
        "<!DOCTYPE html><html lang=\"tr\"><head><meta charset=\"utf-8\">" +
        "<meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><title>Oturum</title>" +
        $"<style>{Style}</style></head><body><div class=\"edu\">" +
        "<h1 style=\"color:#333\">Oturum sonlandırıldı</h1>" +
        "<p>Güvenlik nedeniyle oturumunuz sonlandırıldı. Bu sekmeyi kapatabilirsiniz.</p>" +
        "</div></body></html>";
}
