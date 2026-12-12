# Crypton Phish Sim

Yetkili **kurum içi oltalama farkındalık** simülasyon aracı (Windows, .NET 10, WPF + yerleşik ASP.NET Core
Kestrel sunucu). Simüle oltalama e-postaları gönderir; açılma/tıklama/"veri girildi" olaylarını ölçer ve
yönetime sunulabilir, **şirket (holding) kırılımlı** raporlar üretir.

> **Bu araç kimlik bilgisi (parola) toplamaz.** Sahte giriş formuna girilen hiçbir değer kaydedilmez veya
> iletilmez — yalnızca olay + zaman damgası tutulur. Kimlik, içe aktarılan listedeki kişiye özel takip
> jetonundan belirlenir. Yalnızca **yazılı yetki** ile, kendi kurumunuzun çalışanlarına karşı kullanın.

## Özellikler

- **Kampanyalar, Alıcılar (CSV/AD), Şablonlar, Gönderim, Raporlar, Ayarlar, Denetim** sekmeleri.
- Yerleşik hafif web sunucusu: takip pikseli, tıklama bağlantısı, sahte giriş formu, eğitim sayfası.
- Güvenlik önlemleri: **alan adı allowlist**, **yazılı yetki kapısı**, **parola saklamama**, **denetim günlüğü**,
  opak jetonlar, kısıtlı veri klasörü, **telemetri yok**.
- Metrikler: huni (Gönderildi → Açıldı → Tıklandı → Veri girildi), yüzdeler, **şirket & departman kırılımı**,
  tekrar eden kişiler, tıklamaya kadar süre; **CSV (formül enjeksiyonuna karşı güvenli)** + **Markdown/HTML** rapor.
- Türkçe yerleşik şablonlar (kargo, BT parola, İK bordro, M365) + takip sonrası bilgilendirme e-postası.
- SMTP parolası **DPAPI (CurrentUser)** ile şifrelenir.

## Derleme

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

.NET 10 SDK gereklidir. Çıktı: `dist\CryptonPhishSim.exe` (self-contained, tek dosya, win-x64).

## Kullanım

Ayrıntılar ve **yasal/etik** gereklilikler için [docs/KULLANIM.md](docs/KULLANIM.md).

```
CryptonPhishSim.exe              # Yönetim arayüzü
CryptonPhishSim.exe --serve      # Yalnızca yerleşik takip sunucusu
```
