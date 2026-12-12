using System.Text;

namespace Crypton.PhishSim.Core;

public static class CsvSafe
{
    /// <summary>CSV alanı: her zaman tırnaklanır; formül enjeksiyonuna karşı = + - @ ile başlayan değerlere ' eklenir.</summary>
    public static string Field(string? v)
    {
        v ??= "";
        if (v.Length > 0 && v[0] is '=' or '+' or '-' or '@' or '\t' or '\r' or '\n' or '|' or '%') v = "'" + v;
        return "\"" + v.Replace("\"", "\"\"") + "\"";
    }

    public static string Row(params object?[] fields) => string.Join(",", fields.Select(f => Field(f?.ToString())));
}

/// <summary>CSV alıcı içe aktarımı: ad,e-posta,departman başlıklarını esnek biçimde çözer.</summary>
public static class CsvImport
{
    public static List<Recipient> Parse(string content)
    {
        var rows = ParseRows(content);
        if (rows.Count == 0) throw new UserException("CSV boş.");

        var header = rows[0].Select(h => h.Trim().ToLowerInvariant()).ToList();
        int nameIdx = FindCol(header, "ad", "name", "isim", "adı soyadı", "ad soyad");
        int mailIdx = FindCol(header, "e-posta", "eposta", "email", "e-mail", "mail", "adres");
        int companyIdx = FindCol(header, "şirket", "sirket", "company", "firma", "holding şirketi");
        int deptIdx = FindCol(header, "departman", "department", "birim", "bölüm", "bolum");

        // Başlık yoksa varsayılan sıra: ad,email,şirket,departman
        var dataStart = 0;
        if (mailIdx < 0)
        {
            nameIdx = 0; mailIdx = 1; companyIdx = 2; deptIdx = 3;
        }
        else dataStart = 1;

        var list = new List<Recipient>();
        for (var i = dataStart; i < rows.Count; i++)
        {
            var r = rows[i];
            if (r.All(string.IsNullOrWhiteSpace)) continue;
            string Get(int idx) => idx >= 0 && idx < r.Count ? r[idx].Trim() : "";
            var email = Get(mailIdx);
            if (email.Length == 0) continue;
            list.Add(new Recipient
            {
                Name = Get(nameIdx),
                Email = email,
                Company = Get(companyIdx),
                Department = Get(deptIdx),
            });
        }
        if (list.Count == 0) throw new UserException("CSV'de geçerli satır bulunamadı.");
        return list;
    }

    private static int FindCol(List<string> header, params string[] names)
    {
        for (var i = 0; i < header.Count; i++)
            if (names.Contains(header[i])) return i;
        return -1;
    }

    /// <summary>RFC 4180 benzeri ayrıştırma: tırnak, çift tırnak kaçışı, gömülü virgül/yeni satır.</summary>
    public static List<List<string>> ParseRows(string content)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;
        for (var i = 0; i < content.Length; i++)
        {
            var c = content[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < content.Length && content[i + 1] == '"') { field.Append('"'); i++; }
                    else inQuotes = false;
                }
                else field.Append(c);
            }
            else
            {
                switch (c)
                {
                    case '"': inQuotes = true; break;
                    case ',' or ';': row.Add(field.ToString()); field.Clear(); break;
                    case '\r': break;
                    case '\n':
                        row.Add(field.ToString()); field.Clear();
                        rows.Add(row); row = [];
                        break;
                    default: field.Append(c); break;
                }
            }
        }
        row.Add(field.ToString());
        if (row.Count > 1 || row[0].Length > 0) rows.Add(row);
        return rows;
    }
}
