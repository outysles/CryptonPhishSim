using System.Net;
using System.Net.Mail;

namespace Crypton.PhishSim.Core;

/// <summary>Kurum SMTP sunucusu üzerinden gerçek gönderim (System.Net.Mail). Parola DPAPI ile çözülür.</summary>
public sealed class SmtpMailSender(SmtpSettings settings) : IMailSender
{
    public async Task SendAsync(BuiltMessage m, CancellationToken ct)
    {
        using var client = new SmtpClient(settings.Host, settings.Port)
        {
            EnableSsl = settings.UseStartTls || settings.UseSsl,
            DeliveryMethod = SmtpDeliveryMethod.Network,
        };
        if (settings.UseAuth)
        {
            var pwd = OperatingSystem.IsWindows() ? Dpapi.Unprotect(settings.EncryptedPassword) : "";
            client.Credentials = new NetworkCredential(settings.Username, pwd);
        }

        using var msg = new MailMessage
        {
            From = new MailAddress(m.FromAddress, m.FromName),
            Subject = m.Subject,
            Body = m.HtmlBody,
            IsBodyHtml = true,
        };
        msg.To.Add(new MailAddress(m.ToAddress, string.IsNullOrWhiteSpace(m.ToName) ? m.ToAddress : m.ToName));
        await client.SendMailAsync(msg, ct);
    }
}
