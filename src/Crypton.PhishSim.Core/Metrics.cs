namespace Crypton.PhishSim.Core;

/// <summary>Tek alıcının kampanyadaki durumu: her olayın ilk zaman damgası ve tıklamaya kadar geçen süre.</summary>
public sealed record RecipientMetric(
    Recipient Recipient,
    IReadOnlyDictionary<EventKind, DateTime> First)
{
    public bool Has(EventKind k) => First.ContainsKey(k);
    public bool Sent => Has(EventKind.Gonderildi);
    public bool Delivered => Has(EventKind.Teslim);
    public bool Opened => Has(EventKind.Acildi);
    public bool Clicked => Has(EventKind.Tiklandi);
    public bool DataEntered => Has(EventKind.VeriGirildi);
    public bool Reported => Has(EventKind.Bildirildi);

    /// <summary>Gönderimden ilk tıklamaya kadar geçen süre (varsa).</summary>
    public TimeSpan? TimeToClick =>
        First.TryGetValue(EventKind.Gonderildi, out var s) && First.TryGetValue(EventKind.Tiklandi, out var c) && c >= s
            ? c - s : null;

    public string StatusText => DataEntered ? "Veri girildi" : Clicked ? "Tıkladı" : Opened ? "Açtı" : Reported ? "Bildirdi" : Sent ? "Gönderildi" : "—";
}

public sealed record DepartmentMetric(string Department, int Total, int Opened, int Clicked, int DataEntered, int Reported)
{
    public double ClickRate => Total == 0 ? 0 : 100.0 * Clicked / Total;
}

/// <summary>Holding şirketi (ör. Orion) kırılımı: huni sayıları + yüzdeler + içindeki departmanlar.</summary>
public sealed record CompanyMetric(
    string Company, int Total, int Sent, int Delivered, int Opened, int Clicked, int DataEntered, int Reported,
    List<DepartmentMetric> Departments)
{
    public double Pct(int n) => Total == 0 ? 0 : 100.0 * n / Total;
    public double OpenRate => Pct(Opened);
    public double ClickRate => Pct(Clicked);
    public double DataRate => Pct(DataEntered);
    public double ReportRate => Pct(Reported);
}

/// <summary>Kampanya ölçümleri: huni, yüzdeler, departman kırılımı, tekrar edenler, tıklama süresi.</summary>
public sealed class CampaignMetrics
{
    public int Total { get; init; }
    public int Sent { get; init; }
    public int Delivered { get; init; }
    public int Opened { get; init; }
    public int Clicked { get; init; }
    public int DataEntered { get; init; }
    public int Reported { get; init; }
    public List<RecipientMetric> Recipients { get; init; } = [];
    public List<DepartmentMetric> Departments { get; init; } = [];
    public List<CompanyMetric> Companies { get; init; } = [];
    public TimeSpan? AvgTimeToClick { get; init; }
    public TimeSpan? MedianTimeToClick { get; init; }

    public double Pct(int n) => Total == 0 ? 0 : 100.0 * n / Total;
    public double OpenRate => Pct(Opened);
    public double ClickRate => Pct(Clicked);
    public double DataRate => Pct(DataEntered);
    public double ReportRate => Pct(Reported);

    /// <summary>Belirli bir olayı gerçekleştiren alıcılar (kimlik jeton eşlemesinden gelir, girilen veriden değil).</summary>
    public List<RecipientMetric> With(EventKind k, string? company = null) =>
        Recipients.Where(r => r.Has(k) && (company == null || CompanyKey(r.Recipient) == company)).ToList();

    public static string CompanyKey(Recipient r) => string.IsNullOrWhiteSpace(r.Company) ? "(belirtilmemiş)" : r.Company;
    private static string DeptKey(Recipient r) => string.IsNullOrWhiteSpace(r.Department) ? "(belirtilmemiş)" : r.Department;

    private static List<DepartmentMetric> DeptBreakdown(IEnumerable<RecipientMetric> ms) => ms
        .GroupBy(m => DeptKey(m.Recipient))
        .Select(g => new DepartmentMetric(g.Key, g.Count(),
            g.Count(x => x.Opened), g.Count(x => x.Clicked), g.Count(x => x.DataEntered), g.Count(x => x.Reported)))
        .OrderByDescending(d => d.ClickRate).ThenBy(d => d.Department)
        .ToList();

    public static CampaignMetrics Compute(Campaign c)
    {
        var byToken = new Dictionary<string, Dictionary<EventKind, DateTime>>();
        foreach (var e in c.Events)
        {
            if (!byToken.TryGetValue(e.Token, out var m)) byToken[e.Token] = m = new();
            // İlk oluşumun zaman damgası korunur (olay kaydı idempotent).
            if (!m.TryGetValue(e.Kind, out var existing) || e.Utc < existing) m[e.Kind] = e.Utc;
        }

        var metrics = new List<RecipientMetric>();
        foreach (var r in c.Recipients)
        {
            var first = byToken.TryGetValue(r.Token, out var m) ? m : new Dictionary<EventKind, DateTime>();
            metrics.Add(new RecipientMetric(r, first));
        }

        var depts = DeptBreakdown(metrics);

        var companies = metrics
            .GroupBy(m => CompanyKey(m.Recipient))
            .Select(g => new CompanyMetric(g.Key, g.Count(),
                g.Count(x => x.Sent), g.Count(x => x.Delivered), g.Count(x => x.Opened),
                g.Count(x => x.Clicked), g.Count(x => x.DataEntered), g.Count(x => x.Reported),
                DeptBreakdown(g)))
            .OrderByDescending(c2 => c2.ClickRate).ThenBy(c2 => c2.Company)
            .ToList();

        var ttc = metrics.Select(m => m.TimeToClick).Where(t => t != null).Select(t => t!.Value).OrderBy(t => t).ToList();

        return new CampaignMetrics
        {
            Total = metrics.Count,
            Sent = metrics.Count(m => m.Sent),
            Delivered = metrics.Count(m => m.Delivered),
            Opened = metrics.Count(m => m.Opened),
            Clicked = metrics.Count(m => m.Clicked),
            DataEntered = metrics.Count(m => m.DataEntered),
            Reported = metrics.Count(m => m.Reported),
            Recipients = metrics,
            Departments = depts,
            Companies = companies,
            AvgTimeToClick = ttc.Count == 0 ? null : TimeSpan.FromTicks((long)ttc.Average(t => t.Ticks)),
            MedianTimeToClick = ttc.Count == 0 ? null : ttc[ttc.Count / 2],
        };
    }
}

/// <summary>Belirli bir olayı yapan alıcıların kimlikli listesi (takip sonrası e-posta için) — formül enjeksiyonuna karşı güvenli CSV.</summary>
public static class RecipientListCsv
{
    public static string Export(IEnumerable<RecipientMetric> recipients, EventKind kind)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine(CsvSafe.Row("Ad Soyad", "E-posta", "Şirket", "Departman", "Zaman (yerel)"));
        foreach (var m in recipients.Where(r => r.Has(kind)).OrderBy(r => r.Recipient.Company).ThenBy(r => r.Recipient.Name))
        {
            var ts = m.First.TryGetValue(kind, out var t) ? t.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss") : "";
            sb.AppendLine(CsvSafe.Row(m.Recipient.Name, m.Recipient.Email,
                CampaignMetrics.CompanyKey(m.Recipient), m.Recipient.Department, ts));
        }
        return sb.ToString();
    }
}

public sealed record RepeatOffender(string Email, string Name, string Department, int CampaignsClicked, int CampaignsDataEntered);

public static class RepeatOffenders
{
    /// <summary>Birden fazla kampanyada tıklayan/veri giren kişiler (e-postaya göre), en riskliden sırala.</summary>
    public static List<RepeatOffender> Across(IEnumerable<Campaign> campaigns)
    {
        var map = new Dictionary<string, (Recipient R, int Clicked, int Data)>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in campaigns)
        {
            var m = CampaignMetrics.Compute(c);
            foreach (var rm in m.Recipients)
            {
                if (!rm.Clicked && !rm.DataEntered) continue;
                var key = rm.Recipient.Email;
                map.TryGetValue(key, out var agg);
                agg.R = rm.Recipient;
                if (rm.Clicked) agg.Clicked++;
                if (rm.DataEntered) agg.Data++;
                map[key] = agg;
            }
        }
        return map.Values
            .Where(v => v.Clicked > 1 || v.Data > 0)
            .Select(v => new RepeatOffender(v.R.Email, v.R.Name, v.R.Department, v.Clicked, v.Data))
            .OrderByDescending(o => o.CampaignsDataEntered).ThenByDescending(o => o.CampaignsClicked)
            .ToList();
    }
}
