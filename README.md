<p align="center">
  <img src="docs/readme-hero.png" alt="Crypton Phish Sim" width="100%">
</p>

# Crypton Phish Sim

> Yetkili kurum içi oltalama farkındalık simülasyonu

Crypton Phish Sim, kurum içi ve yetkili oltalama farkındalık kampanyalarını parola toplamadan yürütür: simüle e-posta, açılma / tıklama / sahte forma veri girişi ölçümü, şirket ve departman kırılımlı rapor ve takip sonrası bilgilendirme e-postası.

## Öne çıkanlar

- **Kampanya, alıcı (CSV), şablon, gönderim, rapor ve denetim** sekmeleri; yerleşik Kestrel takip sunucusu
- **Parola saklanmaz:** sahte form değerleri atılır, yalnızca jeton + zaman kaydedilir (birim testiyle doğrulanır)
- **Alan adı izin listesi** (ücretsiz/webmail alanları engellenir), gönderim hız sınırı, 192 bit opak jetonlar
- **Türkçe hazır şablonlar:** kargo, BT parola sıfırlama, İK bordro, Microsoft 365; kırmızı bayrak listeleriyle
- **Huni metrikleri,** şirket / departman kırılımı, tekrar eden riskli kişiler; Markdown / HTML rapor ve CSV listeler
- **Denetim günlüğü** (`audit.log`) ve tıklayanlara bilgilendirme e-postası

## Komut satırı

```text
CryptonPhishSim.exe            # yönetim arayüzü
CryptonPhishSim.exe --serve [--host <adres>] [--port <port>]   # yalnızca takip sunucusu
```

## Güvenlik ve sınırlar

- Yazılı yetki araç tarafından teknik olarak zorunlu tutulmaz; kurum sürecinizle alınmalıdır (başlatmadan önce yalnızca onay penceresi var)
- Alan adı izin listesi varsayılan açıktır, ayarlardan kapatılabilir
- Takip sunucusu düz HTTP dinler; TLS harici bir katmanda sonlandırılmalıdır
- SMTP parolası DPAPI ile şifreli; `audit.log` düz metindir ve bütünlük korumalı değildir

## Hızlı başlangıç

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
# → dist\CryptonPhishSim.exe
```

Derleme için .NET 10 SDK gerekir. Ayrıntılı kullanım: [docs/KULLANIM.md](docs/KULLANIM.md)

## Yetkili kullanım

Yalnızca size ait veya yazılı yetkiniz olan sistemlerde kullanın. Araç savunma, denetim ve farkındalık amaçlıdır; kötüye kullanım sorumluluğu kullanıcıya aittir.

---

<sub>.NET 10 · WPF · Kestrel · Crypton araç ailesinin bir parçasıdır.</sub>
