namespace Crypton.PhishSim.Core;

public enum RecipientClass
{
    /// <summary>Kurum alan adı — gönderime izinli.</summary>
    Kurumsal,
    /// <summary>Ücretsiz/webmail (gmail, hotmail…) — engellenir.</summary>
    Ucretsiz,
    /// <summary>Kurum dışı diğer alan adı — engellenir.</summary>
    Disaridan,
    /// <summary>Geçersiz e-posta biçimi.</summary>
    Gecersiz,
}

/// <summary>Alan adı allowlist uygulaması: yalnızca yapılandırılan kurum alan adlarına gönderime izin verilir.</summary>
public static class DomainRules
{
    /// <summary>Yaygın ücretsiz/webmail sağlayıcıları (açıkça engellenir).</summary>
    public static readonly IReadOnlySet<string> Freemail = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "gmail.com", "googlemail.com", "hotmail.com", "outlook.com", "live.com", "msn.com",
        "yahoo.com", "yandex.com", "yandex.ru", "mail.ru", "proton.me", "protonmail.com",
        "icloud.com", "aol.com", "gmx.com", "zoho.com", "hey.com",
    };

    public static string? DomainOf(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return null;
        var at = email.LastIndexOf('@');
        if (at <= 0 || at == email.Length - 1) return null;
        var local = email[..at];
        var domain = email[(at + 1)..].Trim().ToLowerInvariant();
        if (local.Length == 0 || domain.Length == 0 || !domain.Contains('.') || domain.Contains(' ')) return null;
        if (domain.StartsWith('.') || domain.EndsWith('.') || domain.Contains("..")) return null;
        return domain;
    }

    public static RecipientClass Classify(string? email, IEnumerable<string> companyDomains)
    {
        var domain = DomainOf(email);
        if (domain == null) return RecipientClass.Gecersiz;
        if (companyDomains.Any(d => DomainMatches(domain, d))) return RecipientClass.Kurumsal;
        if (Freemail.Contains(domain)) return RecipientClass.Ucretsiz;
        return RecipientClass.Disaridan;
    }

    private static bool DomainMatches(string domain, string company)
    {
        company = company.Trim().TrimStart('@', '.').ToLowerInvariant();
        if (company.Length == 0) return false;
        return domain.Equals(company, StringComparison.OrdinalIgnoreCase) ||
               domain.EndsWith("." + company, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>İzin veriliyor mu? allowlist kapalıysa yalnızca geçersizler engellenir.</summary>
    public static bool IsAllowed(string? email, AppSettings settings)
    {
        var cls = Classify(email, settings.CompanyDomains);
        if (cls == RecipientClass.Gecersiz) return false;
        if (!settings.EnforceDomainAllowlist) return true;
        return cls == RecipientClass.Kurumsal;
    }

    public static string BlockReason(string? email, AppSettings settings) => Classify(email, settings.CompanyDomains) switch
    {
        RecipientClass.Gecersiz => "Geçersiz e-posta adresi.",
        RecipientClass.Ucretsiz => "Ücretsiz/webmail adresine gönderim engellendi (kurum dışı).",
        RecipientClass.Disaridan => "Kurum dışı alan adına gönderim engellendi.",
        _ => "",
    };
}
