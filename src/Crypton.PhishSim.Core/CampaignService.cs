namespace Crypton.PhishSim.Core;

/// <summary>
/// Kampanyaların tek, iş parçacığı güvenli yetkilisi: olay kaydı (açıldı/tıklandı/veri girildi),
/// gönderim (hız sınırı + allowlist + yetki kapısı) ve takip sonrası bilgilendirme.
/// Web sunucusu ile arayüz aynı örneği paylaşır.
/// </summary>
public sealed class CampaignService
{
    private readonly Store _store;
    private readonly object _lock = new();
    private readonly Dictionary<string, string> _tokenToCampaign = new();
    private readonly Dictionary<string, Campaign> _campaigns = new();
    private DateTime _lastIndexReload = DateTime.UtcNow;

    public CampaignService(Store store)
    {
        _store = store;
        foreach (var c in _store.LoadCampaigns()) Index(c);
    }

    public Store Store => _store;

    private void Index(Campaign c)
    {
        _campaigns[c.Id] = c;
        foreach (var r in c.Recipients)
            if (Tokens.IsValid(r.Token)) _tokenToCampaign[r.Token] = c.Id;
    }

    public Campaign? Get(string id) { lock (_lock) return _campaigns.TryGetValue(id, out var c) ? c : null; }
    public List<Campaign> All() { lock (_lock) return _campaigns.Values.OrderByDescending(c => c.CreatedUtc).ToList(); }

    public void Upsert(Campaign c)
    {
        lock (_lock)
        {
            // Her alıcının benzersiz jetonu olmalı.
            foreach (var r in c.Recipients)
                if (!Tokens.IsValid(r.Token)) r.Token = Tokens.New();
            _store.SaveCampaign(c);
            Index(c);
        }
    }

    public void Delete(string id)
    {
        lock (_lock)
        {
            _store.DeleteCampaign(id);
            if (_campaigns.Remove(id, out var c))
                foreach (var r in c.Recipients) _tokenToCampaign.Remove(r.Token);
        }
    }

    /// <summary>Kampanyayı diskten yeniden okur (başka bir süreç olayları yazmış olabilir) ve bellekteki örneği günceller.</summary>
    public Campaign? ReloadFromDisk(string id)
    {
        lock (_lock)
        {
            var fresh = _store.LoadCampaign(id);
            if (fresh == null) return _campaigns.TryGetValue(id, out var ex) ? ex : null;
            if (_campaigns.TryGetValue(id, out var cur))
            {
                // Seçim referansı korunacak şekilde mevcut örneği güncelle
                cur.Name = fresh.Name;
                cur.TemplateId = fresh.TemplateId;
                cur.Status = fresh.Status;
                cur.StartedUtc = fresh.StartedUtc;
                cur.Authorization = fresh.Authorization;
                cur.Recipients = fresh.Recipients;
                cur.Events = fresh.Events;
                foreach (var r in cur.Recipients)
                    if (Tokens.IsValid(r.Token)) _tokenToCampaign[r.Token] = cur.Id;
                return cur;
            }
            Index(fresh);
            return fresh;
        }
    }

    public (Campaign Campaign, Recipient Recipient)? Resolve(string token)
    {
        lock (_lock)
        {
            if (!Tokens.IsValid(token)) return null;
            if (!_tokenToCampaign.TryGetValue(token, out var cid))
            {
                // Jeton bilinmiyor: başka bir süreçte yeni kampanya/alıcı eklenmiş olabilir — diskten tazele.
                MaybeReloadIndex();
                if (!_tokenToCampaign.TryGetValue(token, out cid)) return null;
            }
            if (!_campaigns.TryGetValue(cid, out var c)) return null;
            var r = c.FindByToken(token);
            return r == null ? null : (c, r);
        }
    }

    /// <summary>Tüm kampanyaları diskten tazeler (jeton indeksini günceller). Aşırı disk erişimini önlemek için kısıtlanır.</summary>
    private void MaybeReloadIndex()
    {
        if ((DateTime.UtcNow - _lastIndexReload).TotalSeconds < 3) return;
        _lastIndexReload = DateTime.UtcNow;
        foreach (var fresh in _store.LoadCampaigns())
        {
            if (_campaigns.TryGetValue(fresh.Id, out var cur))
            {
                cur.Recipients = fresh.Recipients;
                cur.Events = fresh.Events;
                cur.Status = fresh.Status;
            }
            else _campaigns[fresh.Id] = cur = fresh;
            foreach (var r in cur.Recipients)
                if (Tokens.IsValid(r.Token)) _tokenToCampaign[r.Token] = cur.Id;
        }
    }

    /// <summary>
    /// Takip olayı kaydeder. Açıldı/Tıklandı/VeriGirildi/Bildirildi aynı kişi için idempotenttir
    /// (ilk oluşum korunur). Hiçbir durumda kullanıcı girdisi (parola vb.) SAKLANMAZ.
    /// </summary>
    public bool Record(string token, EventKind kind)
    {
        lock (_lock)
        {
            var res = Resolve(token);
            if (res == null) return false;
            var (c, _) = res.Value;
            var dedup = kind is EventKind.Acildi or EventKind.Tiklandi or EventKind.VeriGirildi or EventKind.Bildirildi;
            if (dedup && c.Events.Any(e => e.Token == token && e.Kind == kind)) return false;
            c.Events.Add(new TrackEvent { Token = token, Kind = kind, Utc = DateTime.UtcNow });
            _store.SaveCampaign(c);
            _store.Audit("event", c.Id, $"{kind} · jeton {token[..Math.Min(8, token.Length)]}…");
            return true;
        }
    }

    /// <summary>Formun gönderilmesini işler. Girilen alanlar (ad/e-posta/parola) OKUNUR ve ANINDA atılır;
    /// yalnızca jeton + zaman damgası ("veri girildi" olayı) kaydedilir. Kimlik jeton eşlemesinden gelir.</summary>
    public FormSubmitResult HandleFormSubmit(string token)
    {
        // Tıklama görülmemişse (doğrudan form POST'u) önce tıklamayı kaydet.
        Record(token, EventKind.Tiklandi);
        Record(token, EventKind.VeriGirildi);
        return new FormSubmitResult(token, DateTime.UtcNow);
    }
}

/// <summary>Form gönderimi sonucu: yalnızca jeton + zaman damgası. Parola/ad/e-posta ALANI YOKTUR.</summary>
public sealed record FormSubmitResult(string Token, DateTime Utc);
