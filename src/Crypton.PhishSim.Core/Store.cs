using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Crypton.PhishSim.Core;

/// <summary>Yerel JSON depolama: kampanyalar, şablonlar, ayarlar ve denetim günlüğü. Telemetri yoktur.</summary>
public sealed partial class Store
{
    public const string DataDirEnv = "CRYPTON_PHISH_DATA_DIR";
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };
    private static readonly JsonSerializerOptions AuditJson = new()
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };
    private static readonly object AuditLock = new();

    public string DataDir { get; }
    public string CampaignsDir => Path.Combine(DataDir, "campaigns");
    public string AuditLogPath => Path.Combine(DataDir, "audit.log");
    private string TemplatesPath => Path.Combine(DataDir, "templates.json");
    private string SettingsPath => Path.Combine(DataDir, "settings.json");

    public Store(string? dataDir = null)
    {
        DataDir = dataDir ?? DefaultDataDir();
        Directory.CreateDirectory(DataDir);
        Directory.CreateDirectory(CampaignsDir);
        if (OperatingSystem.IsWindows()) TryRestrictAcl(DataDir);
    }

    public static string DefaultDataDir()
    {
        var env = Environment.GetEnvironmentVariable(DataDirEnv);
        if (!string.IsNullOrWhiteSpace(env)) return Path.GetFullPath(env);
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "CryptonPhishSim");
    }

    [SupportedOSPlatform("windows")]
    private static void TryRestrictAcl(string dir)
    {
        try
        {
            var di = new DirectoryInfo(dir);
            var sec = di.GetAccessControl();
            sec.SetAccessRuleProtection(true, false);
            var admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
            var system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
            var user = WindowsIdentity.GetCurrent().User!;
            foreach (var sid in new[] { admins, system, user })
                sec.AddAccessRule(new FileSystemAccessRule(sid, FileSystemRights.FullControl,
                    InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
            di.SetAccessControl(sec);
        }
        catch { /* ACL kısıtlaması en iyi çabadır; başarısızsa engelleme yapma */ }
    }

    [GeneratedRegex(@"^[\p{L}\p{N}](?:[\p{L}\p{N} _.\-]{0,62}[\p{L}\p{N}])?$")]
    private static partial Regex NameRx();

    public static void ValidateName(string name)
    {
        if (!NameRx().IsMatch(name))
            throw new UserException("Ad 1-64 karakter olmalı; harf, rakam, boşluk, '_', '-' ve '.' içerebilir.");
    }

    // --- Ayarlar ---
    public AppSettings LoadSettings() => Read<AppSettings>(SettingsPath) ?? new AppSettings();
    public void SaveSettings(AppSettings s) => Write(SettingsPath, s);

    // --- Şablonlar ---
    public List<Template> LoadTemplates()
    {
        var saved = Read<List<Template>>(TemplatesPath);
        if (saved is { Count: > 0 }) return saved;
        var builtins = BuiltInTemplates.All();
        Write(TemplatesPath, builtins);
        return builtins;
    }

    public void SaveTemplates(IEnumerable<Template> templates) => Write(TemplatesPath, templates.ToList());

    // --- Kampanyalar ---
    private string CampaignPath(string id)
    {
        if (!Regex.IsMatch(id, @"^[\w\-]{1,40}$")) throw new UserException("Geçersiz kampanya kimliği.");
        return Path.Combine(CampaignsDir, id + ".json");
    }

    public List<Campaign> LoadCampaigns()
    {
        var list = new List<Campaign>();
        foreach (var f in Directory.GetFiles(CampaignsDir, "*.json").Order(StringComparer.Ordinal))
            try { if (Read<Campaign>(f) is { } c) list.Add(c); } catch (UserException) { }
        return list.OrderByDescending(c => c.CreatedUtc).ToList();
    }

    public void SaveCampaign(Campaign c)
    {
        ValidateName(c.Name);
        Write(CampaignPath(c.Id), c);
    }

    public Campaign? LoadCampaign(string id)
    {
        var p = CampaignPath(id);
        return File.Exists(p) ? Read<Campaign>(p) : null;
    }

    public void DeleteCampaign(string id)
    {
        var p = CampaignPath(id);
        if (File.Exists(p)) File.Delete(p);
    }

    /// <summary>Denetim günlüğü: kim / ne zaman / ne yaptı (JSON satırları).</summary>
    public void Audit(string action, string campaign, string detail)
    {
        var line = JsonSerializer.Serialize(new
        {
            utc = DateTime.UtcNow.ToString("o"),
            user = Environment.UserDomainName + "\\" + Environment.UserName,
            machine = Environment.MachineName,
            action,
            campaign,
            detail,
        }, Json.Encoder == null ? new JsonSerializerOptions() : new JsonSerializerOptions { Encoder = Json.Encoder });
        lock (AuditLock) File.AppendAllText(AuditLogPath, line + Environment.NewLine);
    }

    public List<string> ReadAuditTail(int max = 500)
    {
        if (!File.Exists(AuditLogPath)) return [];
        lock (AuditLock)
        {
            var lines = File.ReadAllLines(AuditLogPath);
            return lines.Reverse().Take(max).ToList();
        }
    }

    private static T? Read<T>(string path) where T : class
    {
        if (!File.Exists(path)) return null;
        try { return JsonSerializer.Deserialize<T>(File.ReadAllText(path), Json); }
        catch (JsonException) { throw new UserException($"Veri dosyası okunamadı (bozuk olabilir): {Path.GetFileName(path)}"); }
    }

    private static void Write<T>(string path, T value)
    {
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(value, Json));
        File.Move(tmp, path, overwrite: true);
    }
}
