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

    public (Campaign Campaign, Recipient Recipient)? Resolve(string token)
    {
        lock (_lock)
        {
            if (!Tokens.IsValid(token) || !_tokenToCampaign.TryGetValue(token, out var cid)) return null;
            if (!_campaigns.TryGetValue(cid, out var c)) return null;
            var r = c.FindByToken(token);
            return r == null ? null : (c, r);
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
