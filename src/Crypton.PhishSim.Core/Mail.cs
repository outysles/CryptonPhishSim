using System.Net;

namespace Crypton.PhishSim.Core;

/// <summary>Takip bağlantısı/pikseli URL'leri. URL'de yalnızca opak jeton bulunur.</summary>
public static class Links
{
    public static string Base(string baseUrl) => baseUrl.TrimEnd('/');
    public static string Pixel(string baseUrl, string token) => $"{Base(baseUrl)}/p/{token}.png";
    public static string Click(string baseUrl, string token) => $"{Base(baseUrl)}/c/{token}";
    public static string Submit(string baseUrl, string token) => $"{Base(baseUrl)}/s/{token}";
    public static string Education(string baseUrl, string token) => $"{Base(baseUrl)}/e/{token}";
    public static string Logo(string baseUrl, string token) => $"{Base(baseUrl)}/img/{token}/l.png";
}

public sealed record BuiltMessage(string FromName, string FromAddress, string ToName, string ToAddress, string Subject, string HtmlBody);

public static class MailBuilder
{
    /// <summary>Birleştirme alanlarını doldurur, kişiye özel bağlantı + takip pikseli ekler.</summary>
    public static BuiltMessage Build(Template t, Recipient r, string baseUrl)
    {
        var link = Links.Click(baseUrl, r.Token);
        var pixel = Links.Pixel(baseUrl, r.Token);
        var logo = Links.Logo(baseUrl, r.Token);
        var name = string.IsNullOrWhiteSpace(r.Name) ? "Değerli kullanıcı" : r.Name;

        var body = Merge(t.HtmlBody, name, link, pixel).Replace("{{logo}}", logo);
        if (!body.Contains(pixel))
            body += $"\n<img src=\"{WebUtility.HtmlEncode(pixel)}\" width=\"1\" height=\"1\" alt=\"\" style=\"display:none\">";

        var subject = Merge(t.Subject, name, link, pixel);
        return new BuiltMessage(t.FromName, t.FromAddress, name, r.Email, subject, WrapHtml(subject, body));
    }

    public static string Merge(string template, string name, string link, string pixel) => template
        .Replace("{{ad}}", name)
        .Replace("{{isim}}", name)
        .Replace("{{link}}", link)
        .Replace("{{pixel}}", pixel);

    private static string WrapHtml(string title, string inner) =>
        $"<!DOCTYPE html><html lang=\"tr\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\">" +
        $"<title>{WebUtility.HtmlEncode(title)}</title></head>" +
        "<body style=\"margin:0;padding:0;background:#f2f4f7;font-family:Segoe UI,Arial,sans-serif;color:#1a1a1a\">" +
        inner + "</body></html>";
}

public sealed record SendResult(Recipient Recipient, bool Ok, string? Error);

/// <summary>SMTP gönderim soyutlaması (gerçek gönderim ve testlerde sahte gönderim için).</summary>
public interface IMailSender
{
    Task SendAsync(BuiltMessage message, CancellationToken ct);
}

/// <summary>Testlerde kullanılan, hiçbir şey göndermeyen sahte SMTP istemcisi.</summary>
public sealed class FakeMailSender : IMailSender
{
    public List<BuiltMessage> Sent { get; } = [];
    public Task SendAsync(BuiltMessage message, CancellationToken ct)
    {
        Sent.Add(message);
        return Task.CompletedTask;
    }
}
