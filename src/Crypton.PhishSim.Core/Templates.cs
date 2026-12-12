namespace Crypton.PhishSim.Core;

/// <summary>Yerleşik Türkçe farkındalık şablonları ve her biri için kırmızı bayrak ipuçları.</summary>
public static class BuiltInTemplates
{
    /// <summary>Profesyonel, markalı, tablo tabanlı HTML e-posta kabuğu (gerçek kurumsal e-posta görünümü).
    /// {{ad}}, {{link}}, {{logo}} birleştirme alanlarını kullanır.</summary>
    public static string Shell(string color, string brand, string bodyHtml, string ctaText, string footer)
    {
        // Başlık, CSS/HTML tabanlı markalı banttır (sunucu görseline bağımlı değildir; her istemcide güvenilir görünür).
        const string tpl = """
<table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background:#f2f4f7;padding:24px 0">
<tr><td align="center">
  <table role="presentation" width="600" cellpadding="0" cellspacing="0" style="width:600px;max-width:600px;background:#ffffff;border-radius:10px;overflow:hidden;border:1px solid #e3e6eb">
    <tr><td style="background:__COLOR__;padding:20px 36px;font-family:Segoe UI,Arial,sans-serif">
      <table role="presentation" cellpadding="0" cellspacing="0"><tr>
        <td style="padding-right:12px;vertical-align:middle">
          <table role="presentation" cellpadding="0" cellspacing="0"><tr><td width="40" height="40" align="center" valign="middle"
            style="width:40px;height:40px;background:#ffffff;border-radius:50%;color:__COLOR__;font-weight:bold;font-size:15px;font-family:Segoe UI,Arial,sans-serif">__INIT__</td></tr></table>
        </td>
        <td style="vertical-align:middle;color:#ffffff;font-size:22px;font-weight:bold">__BRAND__</td>
      </tr></table>
    </td></tr>
    <tr><td style="padding:34px 40px;font-family:Segoe UI,Arial,sans-serif;color:#202124;font-size:15px;line-height:1.65">
      __BODY__
      <table role="presentation" cellpadding="0" cellspacing="0" style="margin:30px 0 8px"><tr>
        <td style="background:__COLOR__;border-radius:6px">
          <a href="{{link}}" style="display:inline-block;padding:14px 32px;color:#ffffff;font-weight:bold;font-size:15px;text-decoration:none;font-family:Segoe UI,Arial,sans-serif">__CTA__</a>
        </td></tr>
      </table>
      <p style="color:#9aa0a6;font-size:12px;line-height:1.5;margin:18px 0 0">
        Düğme çalışmıyorsa bu bağlantıyı tarayıcınıza yapıştırın:<br>
        <span style="color:#5f6368">{{link}}</span>
      </p>
    </td></tr>
    <tr><td style="padding:18px 40px;background:#f7f8fa;border-top:1px solid #eceef1;font-family:Segoe UI,Arial,sans-serif;color:#9aa0a6;font-size:11px;line-height:1.5">
      __FOOTER__
    </td></tr>
  </table>
</td></tr></table>
""";
        return tpl.Replace("__COLOR__", color).Replace("__INIT__", Initials(brand)).Replace("__BRAND__", brand)
                  .Replace("__BODY__", bodyHtml).Replace("__CTA__", ctaText).Replace("__FOOTER__", footer);
    }

    private static string Initials(string brand)
    {
        var parts = brand.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return "•";
        // Tek kelimelik marka (ör. HRWEB) için ilk iki harf; çok kelimeli için baş harfler
        if (parts.Length == 1)
            return (parts[0].Length >= 2 ? parts[0][..2] : parts[0]).ToUpperInvariant();
        return (parts[0][..1] + parts[1][..1]).ToUpperInvariant();
    }

    public static List<Template> All() =>
    [
        new()
        {
            Id = "tpl-kargo",
            Name = "Kargo teslimat bildirimi",
            BuiltIn = true,
            FromName = "Kargo Takip",
            FromAddress = "bilgi@kargo-takip-tr.com",
            Subject = "Paketiniz teslim edilemedi — adres doğrulaması gerekli",
            FakePageTitle = "Kargo Takip — Giriş",
            FakePageBrand = "Kargo Takip",
            BrandColor = "#e8601c",
            RedFlags =
            [
                "Gönderen alan adı kurumsal değil (kargo-takip-tr.com — resmi kargo firması değil).",
                "Aciliyet baskısı: \"24 saat içinde\" doğrulama isteniyor.",
                "Bağlantı metni ile gerçek hedef adresi uyuşmuyor.",
                "Kişisel bilgi/giriş bilgisi istiyor.",
            ],
            HtmlBody = Shell("#e8601c", "Kargo Takip",
                """
<p style="margin:0 0 14px">Sayın <b>{{ad}}</b>,</p>
<p style="margin:0 0 14px">Adınıza gelen <b>1 adet paket</b>, adres bilgisi eksik olduğu için teslim edilememiştir.
Paketinizin iadeye çıkmaması için <b>24 saat içinde</b> adresinizi doğrulamanız gerekmektedir.</p>
<p style="margin:0">Takip No: <b>TR-948217635</b> &nbsp;·&nbsp; Durum: <span style="color:#e8601c;font-weight:bold">Teslim edilemedi</span></p>
""",
                "Adresimi doğrula ve teslimatı planla",
                "Bu e-posta Kargo Takip bilgilendirme sistemi tarafından otomatik olarak gönderilmiştir. Lütfen yanıtlamayınız."),
        },
        new()
        {
            Id = "tpl-parola",
            Name = "BT parola sıfırlama",
            BuiltIn = true,
            FromName = "BT Yardım Masası",
            FromAddress = "no-reply@it-support-helpdesk.net",
            Subject = "Parolanızın süresi doluyor — hemen güncelleyin",
            FakePageTitle = "Kurumsal Hesap — Parola Güncelleme",
            FakePageBrand = "BT Yardım Masası",
            BrandColor = "#2b6cb0",
            RedFlags =
            [
                "Gönderen alan adı kurum dışı (it-support-helpdesk.net).",
                "Aciliyet ve tehdit: parola \"bugün\" güncellenmezse hesap kilitlenecek.",
                "Resmî BT süreci e-posta bağlantısıyla parola istemez.",
                "Genel hitap ve imza eksikliği.",
            ],
            HtmlBody = Shell("#2b6cb0", "BT Yardım Masası",
                """
<p style="margin:0 0 14px">Merhaba <b>{{ad}}</b>,</p>
<p style="margin:0 0 14px">Kurumsal hesabınızın parolasının süresi <b>bugün</b> dolacaktır.
Hesabınızın kilitlenmemesi ve e-posta erişiminizin kesilmemesi için parolanızı aşağıdaki bağlantıdan güncelleyin.</p>
<p style="margin:0;background:#fff4f4;border-left:4px solid #e04b4b;padding:10px 14px;color:#8a2a2a">
⚠ İşlem yapılmazsa hesabınız <b>otomatik olarak kilitlenecektir.</b></p>
""",
                "Parolamı şimdi güncelle",
                "BT Yardım Masası · Bu otomatik bir güvenlik bildirimidir."),
        },
        new()
        {
            Id = "tpl-bordro",
            Name = "İK bordro / maaş (HRWEB)",
            BuiltIn = true,
            FromName = "HRWEB",
            FromAddress = "bordro@hrweb-portal.com",
            Subject = "Bordronuz güncellendi — Aralık ödemesi",
            FakePageTitle = "HRWEB — Oturum açın",
            FakePageBrand = "HRWEB",
            BrandColor = "#0b6bcb",
            RedFlags =
            [
                "Gönderen alan adı gerçek HRWEB/kurum adresine ait değil (hrweb-portal.com).",
                "Maaş/para ile ilgili merak uyandıran konu başlığı.",
                "E-posta bağlantısı üzerinden HRWEB'e giriş yapmanızı istiyor (HRWEB'e her zaman adres çubuğundan girin).",
                "Aciliyet ve beklenmeyen bildirim.",
            ],
            HtmlBody = Shell("#0b6bcb", "HRWEB",
                """
<p style="margin:0 0 14px">Sayın <b>{{ad}}</b>,</p>
<p style="margin:0 0 14px">Aralık ayı bordronuz <b>HRWEB</b> üzerinde güncellenmiştir. Net ödeme tutarınızda
<b>değişiklik</b> bulunmaktadır. Ayrıntıları görüntülemek için HRWEB hesabınıza giriş yapın.</p>
<p style="margin:0">Dönem: <b>Aralık 2026</b> &nbsp;·&nbsp; Belge: <b>Bordro_2026_12.pdf</b></p>
""",
                "HRWEB'de bordromu görüntüle",
                "HRWEB İnsan Kaynakları Portalı · Bu e-posta gizlidir ve yalnızca ilgili çalışana yöneliktir."),
        },
        new()
        {
            Id = "tpl-m365",
            Name = "Microsoft 365 oturum uyarısı",
            BuiltIn = true,
            FromName = "Microsoft 365",
            FromAddress = "security@microsoft-365-alerts.com",
            Subject = "Olağan dışı oturum açma etkinliği tespit edildi",
            FakePageTitle = "Microsoft'ta oturum açın",
            FakePageBrand = "Microsoft 365",
            BrandColor = "#0067b8",
            RedFlags =
            [
                "Gönderen alan adı Microsoft'a ait değil (microsoft-365-alerts.com).",
                "Korku/aciliyet: \"hesabınız tehlikede\".",
                "Bağlantı resmî microsoft.com adresine gitmiyor.",
                "Marka logosu/biçimi taklit ediliyor.",
            ],
            HtmlBody = Shell("#0067b8", "Microsoft 365",
                """
<p style="margin:0 0 14px">Merhaba <b>{{ad}}</b>,</p>
<p style="margin:0 0 14px">Hesabınızda <b>tanımadığımız bir konumdan</b> oturum açma denemesi tespit ettik.
Bu siz değilseniz, hesabınızı korumak için hemen kimliğinizi doğrulayın.</p>
<table role="presentation" cellpadding="0" cellspacing="0" style="margin:0 0 4px;font-size:14px;color:#444">
  <tr><td style="padding:3px 16px 3px 0;color:#888">Konum</td><td><b>Kiev, Ukrayna</b></td></tr>
  <tr><td style="padding:3px 16px 3px 0;color:#888">Cihaz</td><td>Windows · Chrome</td></tr>
  <tr><td style="padding:3px 16px 3px 0;color:#888">Zaman</td><td>Bugün, 03:14</td></tr>
</table>
""",
                "Hesabımı güvene al",
                "Microsoft 365 Güvenlik · Bu otomatik bir güvenlik uyarısıdır."),
        },
        new()
        {
            Id = "tpl-bilgilendirme",
            Name = "Takip sonrası bilgilendirme (eğitim)",
            BuiltIn = true,
            FromName = "BT Güvenlik Farkındalık",
            FromAddress = "guvenlik@sirket.local",
            Subject = "Farkındalık testi sonucu — kısa bir hatırlatma",
            FakePageTitle = "",
            FakePageBrand = "",
            BrandColor = "#107c10",
            ShowEmailField = false,
            ShowPasswordField = false,
            RedFlags = [],
            HtmlBody = Shell("#107c10", "BT Güvenlik",
                """
<p style="margin:0 0 14px">Merhaba <b>{{ad}}</b>,</p>
<p style="margin:0 0 14px">Yakın zamanda kurumumuzun <b>iç güvenlik farkındalık çalışması</b> kapsamında gönderilen
simüle oltalama e-postasındaki bağlantıya tıkladınız. Endişelenmeyin — bu bir testti ve <b>hiçbir bilginiz kaydedilmedi.</b></p>
<p style="margin:0">Gerçek oltalama e-postalarını tanımak için kısa eğitim içeriğimize göz atın.
Şüpheli bir e-posta gördüğünüzde lütfen BT Güvenlik ekibine bildirin.</p>
""",
                "Eğitim içeriğini aç",
                "BT Güvenlik Farkındalık Ekibi · Farkındalığınız kurumumuzun güvenliğini güçlendirir."),
        },
    ];
}
