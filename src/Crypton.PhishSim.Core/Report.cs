using System.Net;
using System.Text;

namespace Crypton.PhishSim.Core;

public enum ReportFormat { Markdown, Html }

/// <summary>Yönetime sunulabilir, profesyonel kampanya raporu: holding özeti, şirket kırılımı, departman, tekrar edenler, kimlikli listeler.</summary>
public static class ReportWriter
{
    public static ReportFormat FormatFromPath(string path) =>
        Path.GetExtension(path).ToLowerInvariant() is ".html" or ".htm" ? ReportFormat.Html : ReportFormat.Markdown;

    private static string D(double pct) => pct.ToString("0.0") + "%";
    private static string Ttc(TimeSpan? t) => t == null ? "—" : $"{(int)t.Value.TotalMinutes} dk {t.Value.Seconds} sn";

    // ---------- Markdown ----------
    private static string Md(string? s) => (s ?? "").Replace("|", "\\|").Replace("<", "&lt;").Replace(">", "&gt;");

    public static string Markdown(Campaign c, Template template, CampaignMetrics m)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# Oltalama Farkındalık Raporu — {Md(c.Name)}");
        sb.AppendLine();
        sb.AppendLine($"- **Şablon:** {Md(template.Name)}");
        sb.AppendLine($"- **Durum:** {c.Status}");
        sb.AppendLine($"- **Başlangıç:** {(c.StartedUtc?.ToLocalTime().ToString("yyyy-MM-dd HH:mm") ?? "—")}");
        if (c.Authorization is { } a)
            sb.AppendLine($"- **Yetki:** {Md(a.Approver)} · {a.DateUtc.ToLocalTime():yyyy-MM-dd} · kapsam: {Md(a.Scope)}");
        sb.AppendLine();

        sb.AppendLine("## Holding geneli özet");
        sb.AppendLine();
        sb.AppendLine("| Aşama | Sayı | Oran |");
        sb.AppendLine("|---|---:|---:|");
        sb.AppendLine($"| Gönderildi | {m.Sent} | {D(m.Pct(m.Sent))} |");
        sb.AppendLine($"| Açıldı | {m.Opened} | {D(m.OpenRate)} |");
        sb.AppendLine($"| Tıklandı | {m.Clicked} | {D(m.ClickRate)} |");
        sb.AppendLine($"| Veri girildi | {m.DataEntered} | {D(m.DataRate)} |");
        sb.AppendLine($"| Bildirildi | {m.Reported} | {D(m.ReportRate)} |");
        sb.AppendLine();
        sb.AppendLine($"Toplam alıcı: **{m.Total}** · Ortalama tıklama süresi: **{Ttc(m.AvgTimeToClick)}** (medyan {Ttc(m.MedianTimeToClick)}).");
        sb.AppendLine();

        sb.AppendLine("## Şirket karşılaştırması");
        sb.AppendLine();
        sb.AppendLine("| Şirket | Alıcı | Açıldı | Tıklandı | Veri girildi | Tıklama oranı | Veri oranı |");
        sb.AppendLine("|---|---:|---:|---:|---:|---:|---:|");
        foreach (var co in m.Companies)
            sb.AppendLine($"| {Md(co.Company)} | {co.Total} | {co.Opened} | {co.Clicked} | {co.DataEntered} | {D(co.ClickRate)} | {D(co.DataRate)} |");
        sb.AppendLine();

        foreach (var co in m.Companies)
        {
            sb.AppendLine($"### {Md(co.Company)}");
            sb.AppendLine();
            sb.AppendLine($"Huni: Gönderildi {co.Sent} → Açıldı {co.Opened} ({D(co.OpenRate)}) → Tıklandı {co.Clicked} ({D(co.ClickRate)}) → Veri girildi {co.DataEntered} ({D(co.DataRate)}).");
            sb.AppendLine();
            sb.AppendLine("| Departman | Alıcı | Açıldı | Tıklandı | Veri girildi |");
            sb.AppendLine("|---|---:|---:|---:|---:|");
            foreach (var d in co.Departments)
                sb.AppendLine($"| {Md(d.Department)} | {d.Total} | {d.Opened} | {d.Clicked} | {d.DataEntered} |");
            sb.AppendLine();
        }

        AppendMdRecipientList(sb, "Tıklayan kişiler", m.With(EventKind.Tiklandi), EventKind.Tiklandi);
        AppendMdRecipientList(sb, "Veri giren kişiler", m.With(EventKind.VeriGirildi), EventKind.VeriGirildi);

        sb.AppendLine("---");
        sb.AppendLine("_Kimlik bilgileri, içe aktarılan listeden kişiye özel takip jetonu eşlemesiyle belirlenmiştir; " +
                      "sahte forma girilen hiçbir değer kaydedilmez. Bu rapor yalnızca yetkili iç farkındalık çalışması içindir._");
        return sb.ToString();
    }

    private static void AppendMdRecipientList(StringBuilder sb, string title, List<RecipientMetric> list, EventKind k)
    {
        sb.AppendLine($"## {title} ({list.Count})");
        sb.AppendLine();
        if (list.Count == 0) { sb.AppendLine("Kayıt yok."); sb.AppendLine(); return; }
        sb.AppendLine("| Ad Soyad | E-posta | Şirket | Departman | Zaman |");
        sb.AppendLine("|---|---|---|---|---|");
        foreach (var r in list.OrderBy(x => x.Recipient.Company).ThenBy(x => x.Recipient.Name))
        {
            var ts = r.First.TryGetValue(k, out var t) ? t.ToLocalTime().ToString("yyyy-MM-dd HH:mm") : "";
            sb.AppendLine($"| {Md(r.Recipient.Name)} | {Md(r.Recipient.Email)} | {Md(CampaignMetrics.CompanyKey(r.Recipient))} | {Md(r.Recipient.Department)} | {ts} |");
        }
        sb.AppendLine();
    }

    // ---------- HTML ----------
    private static string E(string? s) => WebUtility.HtmlEncode(s ?? "");

    public static string Html(Campaign c, Template template, CampaignMetrics m)
    {
        var sb = new StringBuilder();
        sb.Append("<!DOCTYPE html><html lang=\"tr\"><head><meta charset=\"utf-8\">");
        sb.Append("<meta http-equiv=\"Content-Security-Policy\" content=\"default-src 'none'; style-src 'unsafe-inline'\">");
        sb.Append($"<title>Oltalama Farkındalık Raporu — {E(c.Name)}</title><style>");
        sb.Append("body{font-family:Segoe UI,Arial,sans-serif;background:#121315;color:#E6E8EC;margin:0;padding:32px}");
        sb.Append("h1,h2,h3{color:#A6FF00}h1{border-bottom:2px solid #A6FF00;padding-bottom:8px}");
        sb.Append("table{border-collapse:collapse;width:100%;margin:12px 0 28px}td,th{border:1px solid #30333A;padding:7px 10px;font-size:13px;text-align:left}");
        sb.Append("th{background:#222428;color:#9CA1AA}td.n,th.n{text-align:right}");
        sb.Append(".kpi{display:inline-block;background:#1A1B1E;border:1px solid #30333A;border-radius:8px;padding:14px 20px;margin:0 12px 12px 0}");
        sb.Append(".kpi b{display:block;font-size:26px;color:#A6FF00}.kpi span{color:#9CA1AA;font-size:12px}");
        sb.Append(".bar{background:#2B2E33;border-radius:4px;height:22px;position:relative;margin:4px 0}");
        sb.Append(".bar>i{display:block;height:100%;background:#A6FF00;border-radius:4px}.bar>em{position:absolute;left:8px;top:2px;font-style:normal;color:#121314;font-size:12px;font-weight:600}");
        sb.Append(".muted{color:#6C717A;font-size:12px}</style></head><body>");

        sb.Append($"<h1>Oltalama Farkındalık Raporu — {E(c.Name)}</h1>");
        sb.Append($"<p class=\"muted\">Şablon: {E(template.Name)} · Durum: {c.Status} · Başlangıç: {E(c.StartedUtc?.ToLocalTime().ToString("yyyy-MM-dd HH:mm") ?? "—")}");
        if (c.Authorization is { } a) sb.Append($" · Yetki: {E(a.Approver)} ({a.DateUtc.ToLocalTime():yyyy-MM-dd})");
        sb.Append("</p>");

        // KPI kutuları
        sb.Append("<h2>Holding geneli</h2><div>");
        Kpi(sb, m.Total, "Toplam alıcı");
        Kpi(sb, m.Opened, $"Açıldı ({D(m.OpenRate)})");
        Kpi(sb, m.Clicked, $"Tıklandı ({D(m.ClickRate)})");
        Kpi(sb, m.DataEntered, $"Veri girildi ({D(m.DataRate)})");
        Kpi(sb, m.Reported, $"Bildirildi ({D(m.ReportRate)})");
        sb.Append("</div>");

        // Huni
        sb.Append("<h3>Huni</h3>");
        Funnel(sb, "Gönderildi", m.Sent, m.Total);
        Funnel(sb, "Açıldı", m.Opened, m.Total);
        Funnel(sb, "Tıklandı", m.Clicked, m.Total);
        Funnel(sb, "Veri girildi", m.DataEntered, m.Total);
        sb.Append($"<p class=\"muted\">Ortalama tıklama süresi: {Ttc(m.AvgTimeToClick)} (medyan {Ttc(m.MedianTimeToClick)}).</p>");

        // Şirket karşılaştırması
        sb.Append("<h2>Şirket karşılaştırması</h2><table><tr><th>Şirket</th><th class=\"n\">Alıcı</th><th class=\"n\">Açıldı</th><th class=\"n\">Tıklandı</th><th class=\"n\">Veri girildi</th><th class=\"n\">Tıklama oranı</th><th class=\"n\">Veri oranı</th></tr>");
        foreach (var co in m.Companies)
            sb.Append($"<tr><td>{E(co.Company)}</td><td class=\"n\">{co.Total}</td><td class=\"n\">{co.Opened}</td><td class=\"n\">{co.Clicked}</td><td class=\"n\">{co.DataEntered}</td><td class=\"n\">{D(co.ClickRate)}</td><td class=\"n\">{D(co.DataRate)}</td></tr>");
        sb.Append("</table>");

        foreach (var co in m.Companies)
        {
            sb.Append($"<h3>{E(co.Company)}</h3>");
            Funnel(sb, "Gönderildi", co.Sent, co.Total);
            Funnel(sb, "Açıldı", co.Opened, co.Total);
            Funnel(sb, "Tıklandı", co.Clicked, co.Total);
            Funnel(sb, "Veri girildi", co.DataEntered, co.Total);
            sb.Append("<table><tr><th>Departman</th><th class=\"n\">Alıcı</th><th class=\"n\">Açıldı</th><th class=\"n\">Tıklandı</th><th class=\"n\">Veri girildi</th></tr>");
            foreach (var d in co.Departments)
                sb.Append($"<tr><td>{E(d.Department)}</td><td class=\"n\">{d.Total}</td><td class=\"n\">{d.Opened}</td><td class=\"n\">{d.Clicked}</td><td class=\"n\">{d.DataEntered}</td></tr>");
            sb.Append("</table>");
        }

        AppendHtmlRecipientList(sb, "Tıklayan kişiler", m.With(EventKind.Tiklandi), EventKind.Tiklandi);
        AppendHtmlRecipientList(sb, "Veri giren kişiler", m.With(EventKind.VeriGirildi), EventKind.VeriGirildi);

        sb.Append("<p class=\"muted\">Kimlik bilgileri, içe aktarılan listeden kişiye özel takip jetonu eşlemesiyle belirlenmiştir; " +
                  "sahte forma girilen hiçbir değer kaydedilmez. Bu rapor yalnızca yetkili iç farkındalık çalışması içindir.</p>");
        sb.Append("</body></html>");
        return sb.ToString();
    }

    private static void Kpi(StringBuilder sb, int n, string label) =>
        sb.Append($"<div class=\"kpi\"><b>{n}</b><span>{E(label)}</span></div>");

    private static void Funnel(StringBuilder sb, string label, int n, int total)
    {
        var pct = total == 0 ? 0 : 100.0 * n / total;
        sb.Append($"<div class=\"bar\"><i style=\"width:{pct.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)}%\"></i><em>{E(label)}: {n} ({D(pct)})</em></div>");
    }

    private static void AppendHtmlRecipientList(StringBuilder sb, string title, List<RecipientMetric> list, EventKind k)
    {
        sb.Append($"<h2>{E(title)} ({list.Count})</h2>");
        if (list.Count == 0) { sb.Append("<p class=\"muted\">Kayıt yok.</p>"); return; }
        sb.Append("<table><tr><th>Ad Soyad</th><th>E-posta</th><th>Şirket</th><th>Departman</th><th>Zaman</th></tr>");
        foreach (var r in list.OrderBy(x => x.Recipient.Company).ThenBy(x => x.Recipient.Name))
        {
            var ts = r.First.TryGetValue(k, out var t) ? t.ToLocalTime().ToString("yyyy-MM-dd HH:mm") : "";
            sb.Append($"<tr><td>{E(r.Recipient.Name)}</td><td>{E(r.Recipient.Email)}</td><td>{E(CampaignMetrics.CompanyKey(r.Recipient))}</td><td>{E(r.Recipient.Department)}</td><td>{E(ts)}</td></tr>");
        }
        sb.Append("</table>");
    }

    public static string Render(ReportFormat f, Campaign c, Template t, CampaignMetrics m) =>
        f == ReportFormat.Html ? Html(c, t, m) : Markdown(c, t, m);
}
