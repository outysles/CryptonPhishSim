using System.DirectoryServices;
using System.Runtime.Versioning;
using System.Security;

namespace Crypton.PhishSim.Core;

public sealed class AdImportOptions
{
    /// <summary>LDAP yolu, ör. "LDAP://DC=sirket,DC=local" veya belirli bir OU.</summary>
    public string LdapPath { get; set; } = "";
    public string Filter { get; set; } = "(&(objectCategory=person)(objectClass=user)(mail=*))";
    /// <summary>Boş ise mevcut Windows oturumu kullanılır (entegre kimlik doğrulama).</summary>
    public string? Username { get; set; }
    public string CompanyAttribute { get; set; } = "company";
    public string DepartmentAttribute { get; set; } = "department";
    public int PageSize { get; set; } = 500;
}

/// <summary>Active Directory'den salt-okunur alıcı içe aktarımı. Kimlik bilgileri yalnızca bellekte tutulur (SecureString).</summary>
[SupportedOSPlatform("windows")]
public static class AdImport
{
    public static List<Recipient> Query(AdImportOptions o, SecureString? password)
    {
        if (string.IsNullOrWhiteSpace(o.LdapPath)) throw new UserException("LDAP yolu gereklidir.");

        using var entry = password == null || string.IsNullOrEmpty(o.Username)
            ? new DirectoryEntry(o.LdapPath)
            : new DirectoryEntry(o.LdapPath, o.Username, SecureToString(password), AuthenticationTypes.Secure);

        using var searcher = new DirectorySearcher(entry)
        {
            Filter = o.Filter,
            PageSize = o.PageSize,
            SearchScope = SearchScope.Subtree,
        };
        searcher.PropertiesToLoad.AddRange(["displayName", "cn", "mail", o.CompanyAttribute, o.DepartmentAttribute]);

        var list = new List<Recipient>();
        using var results = searcher.FindAll();
        foreach (SearchResult r in results)
        {
            var mail = Get(r, "mail");
            if (string.IsNullOrWhiteSpace(mail)) continue;
            list.Add(new Recipient
            {
                Name = Get(r, "displayName") is { Length: > 0 } dn ? dn : Get(r, "cn"),
                Email = mail,
                Company = o.CompanyAttribute.StartsWith("ou:", StringComparison.OrdinalIgnoreCase)
                    ? OuFromPath(r.Path, o.CompanyAttribute[3..])
                    : Get(r, o.CompanyAttribute),
                Department = Get(r, o.DepartmentAttribute),
            });
        }
        return list;
    }

    private static string Get(SearchResult r, string prop) =>
        r.Properties.Contains(prop) && r.Properties[prop].Count > 0 ? r.Properties[prop][0]?.ToString() ?? "" : "";

    /// <summary>OU eşlemesi: dağıtılmış addaki ilk OU= bileşenini şirket adı olarak döndürür.</summary>
    private static string OuFromPath(string path, string _)
    {
        var idx = path.IndexOf("OU=", StringComparison.OrdinalIgnoreCase);
        if (idx < 0) return "";
        var rest = path[(idx + 3)..];
        var end = rest.IndexOf(',');
        return end < 0 ? rest : rest[..end];
    }

    private static string SecureToString(SecureString s)
    {
        var ptr = System.Runtime.InteropServices.Marshal.SecureStringToGlobalAllocUnicode(s);
        try { return System.Runtime.InteropServices.Marshal.PtrToStringUni(ptr) ?? ""; }
        finally { System.Runtime.InteropServices.Marshal.ZeroFreeGlobalAllocUnicode(ptr); }
    }
}
