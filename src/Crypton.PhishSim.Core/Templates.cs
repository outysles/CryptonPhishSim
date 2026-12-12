namespace Crypton.PhishSim.Core;

/// <summary>Yerleşik Türkçe farkındalık şablonları ve her biri için kırmızı bayrak ipuçları.</summary>
public static class BuiltInTemplates
{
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
            RedFlags =
            [
                "Gönderen alan adı kurumsal değil (kargo-takip-tr.com — resmi kargo firması değil).",
                "Aciliyet baskısı: \"24 saat içinde\" doğrulama isteniyor.",
                "Bağlantı metni ile gerçek hedef adresi uyuşmuyor.",
                "Kişisel bilgi/giriş bilgisi istiyor.",
            ],
            HtmlBody = """
<p>Sayın {{ad}},</p>
<p>Adınıza gelen <b>1 adet paket</b> adres bilgisi eksik olduğu için teslim edilememiştir.
Paketinizin iadeye çıkmaması için <b>24 saat içinde</b> adresinizi doğrulamanız gerekmektedir.</p>
<p><a href="{{link}}">Adresimi doğrula ve teslimatı planla</a></p>
<p>Teşekkürler,<br>Kargo Takip Ekibi</p>
""",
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
            RedFlags =
            [
                "Gönderen alan adı kurum dışı (it-support-helpdesk.net).",
                "Aciliyet ve tehdit: parola \"bugün\" güncellenmezse hesap kilitlenecek.",
                "Resmî BT süreci e-posta bağlantısıyla parola istemez.",
                "Genel hitap ve imza eksikliği.",
            ],
            HtmlBody = """
<p>Merhaba {{ad}},</p>
<p>Kurumsal hesabınızın parolasının süresi <b>bugün</b> dolacaktır. Hesabınızın kilitlenmemesi için
parolanızı aşağıdaki bağlantıdan hemen güncelleyin.</p>
<p><a href="{{link}}">Parolamı şimdi güncelle</a></p>
<p>BT Yardım Masası</p>
""",
        },
        new()
        {
            Id = "tpl-bordro",
            Name = "İK bordro / maaş",
            BuiltIn = true,
            FromName = "İnsan Kaynakları",
            FromAddress = "ik@sirket-bordro.com",
            Subject = "Bordronuz güncellendi — Aralık ödemesi",
            FakePageTitle = "Bordro Portalı — Giriş",
            FakePageBrand = "Bordro Portalı",
            RedFlags =
            [
                "Gönderen alan adı gerçek kuruma ait değil (sirket-bordro.com).",
                "Maaş/para ile ilgili merak uyandıran konu başlığı.",
                "Harici bir portala giriş yapmanızı istiyor.",
                "Beklenmeyen ek/bağlantı.",
            ],
            HtmlBody = """
<p>Sayın {{ad}},</p>
<p>Aralık ayı bordronuz güncellenmiştir. Net ödeme tutarınızda değişiklik bulunmaktadır.
Ayrıntıları görmek için bordro portalına giriş yapın.</p>
<p><a href="{{link}}">Bordromu görüntüle</a></p>
<p>İnsan Kaynakları</p>
""",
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
            RedFlags =
            [
                "Gönderen alan adı Microsoft'a ait değil (microsoft-365-alerts.com).",
                "Korku/aciliyet: \"hesabınız tehlikede\".",
                "Bağlantı resmî microsoft.com adresine gitmiyor.",
                "Marka logosu/biçimi taklit ediliyor.",
            ],
            HtmlBody = """
<p>Merhaba {{ad}},</p>
<p>Hesabınızda <b>tanımadığımız bir konumdan</b> oturum açma denemesi tespit ettik.
Bu siz değilseniz, hesabınızı korumak için hemen kimliğinizi doğrulayın.</p>
<p><a href="{{link}}">Hesabımı güvene al</a></p>
<p>Microsoft 365 Güvenlik Ekibi</p>
""",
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
            ShowEmailField = false,
            ShowPasswordField = false,
            RedFlags = [],
            HtmlBody = """
<p>Merhaba {{ad}},</p>
<p>Yakın zamanda kurumumuzun <b>iç güvenlik farkındalık çalışması</b> kapsamında gönderilen
simüle oltalama e-postasındaki bağlantıya tıkladınız. Endişelenmeyin — bu bir testti ve
<b>hiçbir bilginiz kaydedilmedi.</b></p>
<p>Gerçek oltalama e-postalarını tanımak için kısa ipuçları ve eğitim içeriğimize göz atmanızı rica ederiz.
Şüpheli bir e-posta gördüğünüzde lütfen BT Güvenlik ekibine bildirin.</p>
<p>Teşekkürler,<br>BT Güvenlik Farkındalık Ekibi</p>
""",
        },
    ];
}
