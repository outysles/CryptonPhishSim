# Crypton Phish Sim

> Yetkili kurum içi oltalama farkındalık simülasyonu — ölçüm var, parola toplama yok.

![Crypton Phish Sim](docs/hero.jpg)

Kampanya, alıcı, şablon, gönderim ve holding kırılımlı raporlar. Yerleşik Kestrel takip sunucusu. **Sahte forma girilen hiçbir parola kaydedilmez.**

## Öne çıkanlar

- Kampanyalar / Alıcılar (CSV-AD) / Şablonlar / Raporlar / Denetim
- Takip pikseli, tıklama, sahte giriş + eğitim sayfası
- Alan adı allowlist + yazılı yetki kapısı + denetim günlüğü
- Huni metrikleri, şirket & departman kırılımı
- Türkçe yerleşik şablonlar (kargo, BT, İK, M365)

## Hızlı başlangıç

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
# → dist\CryptonPhishSim.exe
CryptonPhishSim.exe              # Yönetim arayüzü
CryptonPhishSim.exe --serve      # Yalnızca takip sunucusu
```

Yasal/etik gereklilikler: [docs/KULLANIM.md](docs/KULLANIM.md)
