namespace Crypton.PhishSim.Core;

/// <summary>Gönderim akışı: yetki kapısı, alan adı allowlist, hız sınırı; takip sonrası bilgilendirme.</summary>
public sealed class CampaignSender(CampaignService service, AppSettings settings, IMailSender sender)
{
    public int DelayMs => settings.MaxPerMinute > 0 ? (int)(60000.0 / settings.MaxPerMinute) : 0;

    /// <summary>Yetki kapısı: güvenlik önlemi açıkken tam bir yetki kaydı olmadan gönderim yapılamaz.</summary>
    public void EnsureAuthorized(Campaign c)
    {
        if (settings.RequireAuthorization && c.Authorization?.IsComplete != true)
            throw new NotAuthorizedException("Yazılı yetki kaydı (onaylayan + kapsam) olmadan kampanya başlatılamaz. Ayarlar'dan yetki kaydını girin veya güvenlik önlemini bilinçli olarak kapatın.");
    }

    public async Task<List<SendResult>> SendCampaignAsync(Campaign c, Template template, IProgress<SendResult>? progress, CancellationToken ct)
    {
        EnsureAuthorized(c);
        service.Store.Audit("campaign-start", c.Id, $"{c.Recipients.Count} alıcı, şablon {template.Name}, onaylayan {c.Authorization?.Approver}");
        c.Status = CampaignStatus.Calisiyor;
        c.StartedUtc = DateTime.UtcNow;
        service.Upsert(c);

        var results = await SendToAsync(c, c.Recipients, template, "gönderim", progress, ct);

        c.Status = ct.IsCancellationRequested ? CampaignStatus.Durduruldu : CampaignStatus.Tamamlandi;
        service.Upsert(c);
        service.Store.Audit("campaign-finish", c.Id, $"{results.Count(r => r.Ok)} gönderildi, {results.Count(r => !r.Ok)} atlandı/başarısız");
        return results;
    }

    /// <summary>Takip sonrası bilgilendirme/eğitim e-postası: tam olarak verilen (tıklayan/veri giren) kişilere gönderir.</summary>
    public async Task<List<SendResult>> SendFollowUpAsync(Campaign c, IEnumerable<Recipient> recipients, Template followUp, IProgress<SendResult>? progress, CancellationToken ct)
    {
        var list = recipients.ToList();
        service.Store.Audit("followup-start", c.Id, $"{list.Count} alıcıya bilgilendirme, şablon {followUp.Name}");
        var results = await SendToAsync(c, list, followUp, "bilgilendirme", progress, ct);
        service.Store.Audit("followup-finish", c.Id, $"{results.Count(r => r.Ok)} gönderildi");
        return results;
    }

    private async Task<List<SendResult>> SendToAsync(Campaign c, List<Recipient> recipients, Template template, string label, IProgress<SendResult>? progress, CancellationToken ct)
    {
        var results = new List<SendResult>();
        var first = true;
        foreach (var r in recipients)
        {
            if (ct.IsCancellationRequested) break;

            if (!DomainRules.IsAllowed(r.Email, settings))
            {
                var reason = DomainRules.BlockReason(r.Email, settings);
                service.Store.Audit("blocked", c.Id, $"{r.Email}: {reason}");
                var blocked = new SendResult(r, false, reason);
                results.Add(blocked);
                progress?.Report(blocked);
                continue;
            }

            if (!first && DelayMs > 0) await Task.Delay(DelayMs, ct);
            first = false;

            SendResult sr;
            try
            {
                var msg = MailBuilder.Build(template, r, settings.BaseUrl);
                await sender.SendAsync(msg, ct);
                if (label == "gönderim")
                {
                    service.Record(r.Token, EventKind.Gonderildi);
                    service.Record(r.Token, EventKind.Teslim); // en iyi çaba: SMTP kabul etti
                }
                sr = new SendResult(r, true, null);
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex)
            {
                service.Store.Audit("send-error", c.Id, $"{r.Email}: {ex.Message}");
                sr = new SendResult(r, false, ex.Message);
            }
            results.Add(sr);
            progress?.Report(sr);
        }
        return results;
    }

    /// <summary>Kendine test gönderimi: şablonu geçici bir alıcıya gönderir (takip kaydı yapmaz).</summary>
    public async Task TestSendAsync(Template template, string toEmail, CancellationToken ct)
    {
        var r = new Recipient { Name = "Test", Email = toEmail, Token = Tokens.New() };
        var msg = MailBuilder.Build(template, r, settings.BaseUrl);
        await sender.SendAsync(msg, ct);
    }
}
