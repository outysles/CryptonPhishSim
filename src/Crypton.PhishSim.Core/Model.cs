namespace Crypton.PhishSim.Core;

/// <summary>Kullanıcıya gösterilebilir, beklenen hata (geçersiz girdi vb.).</summary>
public sealed class UserException(string message) : Exception(message);

/// <summary>Yetki kaydı olmadan kampanya başlatılamaz.</summary>
public sealed class NotAuthorizedException(string message) : Exception(message);

/// <summary>İzin verilmeyen (kurum dışı / ücretsiz) alan adına gönderim engeli.</summary>
public sealed class DomainBlockedException(string message) : Exception(message);

public enum EventKind
{
    /// <summary>E-posta gönderildi.</summary>
    Gonderildi,
    /// <summary>SMTP sunucusu teslim aldı (en iyi çaba).</summary>
    Teslim,
    /// <summary>Takip pikseli yüklendi (açıldı).</summary>
    Acildi,
    /// <summary>Bağlantıya tıklandı.</summary>
    Tiklandi,
    /// <summary>Sahte formda "veri girildi" (parola ASLA saklanmaz).</summary>
    VeriGirildi,
    /// <summary>Kullanıcı oltalamayı bildirdi (elle/CSV ile içe aktarılır).</summary>
    Bildirildi,
}

public enum CampaignStatus { Taslak, Calisiyor, Durduruldu, Tamamlandi }

/// <summary>Kampanya öncesi yazılı yetki kaydı (onaylayan / tarih / kapsam / not).</summary>
public sealed class Authorization
{
    public string Approver { get; set; } = "";
    public DateTime DateUtc { get; set; } = DateTime.UtcNow;
    public string Scope { get; set; } = "";
    public string Note { get; set; } = "";

    public bool IsComplete => !string.IsNullOrWhiteSpace(Approver) && !string.IsNullOrWhiteSpace(Scope);
}

public sealed class Recipient
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    /// <summary>Holding içindeki şirket (ör. Orion). Rapor kırılımlarının temel boyutudur.</summary>
    public string Company { get; set; } = "";
    public string Department { get; set; } = "";
    /// <summary>Bağlantı ve pikselde kullanılan, kişiye özel opak jeton (URL'de PII yok).</summary>
    public string Token { get; set; } = "";
}

/// <summary>Tek bir takip olayı: kişi jetonu, tür ve zaman damgası. Parola/PII içermez.</summary>
public sealed class TrackEvent
{
    public string Token { get; set; } = "";
    public EventKind Kind { get; set; }
    public DateTime Utc { get; set; } = DateTime.UtcNow;
}

public sealed class Campaign
{
    public string Id { get; set; } = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff");
    public string Name { get; set; } = "";
    public string TemplateId { get; set; } = "";
    public CampaignStatus Status { get; set; } = CampaignStatus.Taslak;
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public DateTime? StartedUtc { get; set; }
    public Authorization? Authorization { get; set; }
    public List<Recipient> Recipients { get; set; } = [];
    /// <summary>Takip olayları (açıldı/tıklandı/veri girildi…). Parola içermez.</summary>
    public List<TrackEvent> Events { get; set; } = [];

    public Recipient? FindByToken(string token) => Recipients.FirstOrDefault(r => r.Token == token);
}

/// <summary>Düzenlenebilir oltalama farkındalık şablonu: e-posta + eşleşen sahte sayfa + eğitim sayfası.</summary>
public sealed class Template
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public string FromName { get; set; } = "";
    public string FromAddress { get; set; } = "";
    public string Subject { get; set; } = "";
    /// <summary>HTML gövde; {{ad}} {{link}} {{pixel}} birleştirme alanlarını destekler.</summary>
    public string HtmlBody { get; set; } = "";
    /// <summary>Sahte giriş sayfası başlığı (ör. "Microsoft 365 oturum açma").</summary>
    public string FakePageTitle { get; set; } = "";
    public string FakePageBrand { get; set; } = "";
    /// <summary>Marka rengi (başlık bandı, buton ve logo için). HTML hex.</summary>
    public string BrandColor { get; set; } = "#0067b8";
    // Sahte giriş sayfası içeriği (tamamen düzenlenebilir)
    /// <summary>İsteğe bağlı logo görseli URL'si. Boşsa marka adı + baş harf rozeti gösterilir.</summary>
    public string FakePageLogoUrl { get; set; } = "";
    /// <summary>Giriş kartı başlığı (ör. "Oturum açın").</summary>
    public string FakePageHeading { get; set; } = "Oturum açın";
    /// <summary>Başlık altı açıklama. Boşsa "{marka} hesabınızla devam edin" kullanılır.</summary>
    public string FakePageSubtitle { get; set; } = "";
    /// <summary>Giriş butonu metni.</summary>
    public string FakePageButtonText { get; set; } = "Giriş yap";
    /// <summary>Eğitim sayfasında gösterilecek, bu e-postadaki kırmızı bayraklar.</summary>
    public List<string> RedFlags { get; set; } = [];
    public bool BuiltIn { get; set; }
    // Sahte formda hangi alanlar gösterilsin (gerçekçilik için). Girilen değerler ASLA saklanmaz.
    public bool ShowNameField { get; set; }
    public bool ShowEmailField { get; set; } = true;
    public bool ShowPasswordField { get; set; } = true;
}

public sealed class SmtpSettings
{
    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;
    public bool UseStartTls { get; set; } = true;
    public bool UseSsl { get; set; }
    public bool UseAuth { get; set; } = true;
    public string Username { get; set; } = "";
    /// <summary>DPAPI (CurrentUser) ile şifrelenmiş parola (base64). Düz metin saklanmaz.</summary>
    public string EncryptedPassword { get; set; } = "";
}

public sealed class AppSettings
{
    public SmtpSettings Smtp { get; set; } = new();
    /// <summary>Takip bağlantılarının/pikselin üretileceği temel adres (ör. https://guvenlik.sirket.local:8443).</summary>
    public string BaseUrl { get; set; } = "http://localhost:8080";
    public string ListenHost { get; set; } = "localhost";
    public int ListenPort { get; set; } = 8080;
    /// <summary>Gönderime izin verilen kurum alan adları (allowlist).</summary>
    public List<string> CompanyDomains { get; set; } = [];
    /// <summary>Güvenlik önlemleri (varsayılan AÇIK).</summary>
    public bool RequireAuthorization { get; set; } = true;
    public bool EnforceDomainAllowlist { get; set; } = true;
    /// <summary>Dakikada gönderilecek en fazla e-posta (hız sınırı).</summary>
    public int MaxPerMinute { get; set; } = 30;
    public string ItContact { get; set; } = "BT Güvenlik — guvenlik@sirket.local";
    public string HrContact { get; set; } = "İnsan Kaynakları — ik@sirket.local";
    /// <summary>Holding şirketleri (filtre/karşılaştırma için önceden tanımlanabilir).</summary>
    public List<string> Companies { get; set; } = [];
    /// <summary>AD'den Şirket değerini hangi öznitelikten alalım (ör. "company"). OU eşlemesi için "ou:..." da kullanılabilir.</summary>
    public string AdCompanyAttribute { get; set; } = "company";
    public string AdDepartmentAttribute { get; set; } = "department";
    /// <summary>Takip sonrası bilgilendirme/eğitim e-postası için şablon kimliği.</summary>
    public string FollowUpTemplateId { get; set; } = "tpl-bilgilendirme";
}
