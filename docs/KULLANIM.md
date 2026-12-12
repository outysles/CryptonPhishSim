# Crypton Phish Sim — Kullanım Kılavuzu

Crypton Phish Sim, **yetkili kurum içi oltalama (phishing) farkındalık** kampanyaları yürütmek için
tasarlanmış bir Windows masaüstü uygulamasıdır. Çalışanlara simüle oltalama e-postaları gönderir,
kimlerin **açtığını / tıkladığını / sahte forma veri girdiğini** ölçer ve yönetime sunulabilir raporlar üretir.

> Bu araç **kimlik bilgisi (parola) toplamaz.** Sahte giriş formuna yazılan hiçbir değer kaydedilmez veya
> iletilmez; yalnızca "veri girildi" olayı + zaman damgası tutulur. Kimlik, içe aktardığınız listedeki kişiye
> özel takip jetonundan belirlenir.

---

## ⚖️ Yasal ve etik uyarı (önce okuyun)

- Bu aracı **YALNIZCA** yönetim/İK/hukuk biriminizden alınmış **yazılı yetki** ile, **kendi kurumunuzun
  çalışanlarına** karşı kullanın.
- **KVKK** ve ilgili yerel mevzuata uyun; gerekiyorsa çalışan temsilcilerini / işçi kurulunu bilgilendirin.
- Bu aracı **gerçek kimlik bilgisi yakalamak** için **asla** kullanmayın. Araç bunu bilinçli olarak yapmaz:
  sahte form girdileri sunucuda okunur ve **anında atılır.**
- Yazılı yetkiyi (onaylayan, kapsam, tarih) **kurum süreçlerinizle (elle)** alın ve saklayın. Tüm kampanya
  eylemleri uygulamanın denetim günlüğüne (kim/ne zaman/ne) ayrıca kaydedilir.
- Uygulama **telemetri göndermez**; tüm veriler yalnızca çalıştığı bilgisayarda tutulur.

---

## Güvenlik önlemleri (yerleşik)

- **Alan adı allowlist:** Yalnızca yapılandırdığınız kurum alan adlarına gönderim yapılır. Kurum dışı ve
  ücretsiz/webmail (gmail, hotmail…) adresleri **engellenir**.
- **Yazılı yetki (kurum dışı):** Yazılı yetki yönetim/İK/hukuktan **kurum süreçlerinizle (elle)** alınır; kampanyayı yalnızca bu yetkiye sahipken başlatın.
- **Parola saklanmaz:** Sunucu form gönderimini işlerken girilen değerleri atar; yalnızca boolean olay +
  zaman damgası kaydeder (birim testiyle doğrulanır).
- **Denetim günlüğü:** Oluştur / başlat / durdur / gönder / olay / dışa aktar eylemleri `audit.log` dosyasına
  kim–ne zaman–ne olarak yazılır.
- **Opak jetonlar:** Bağlantı ve piksel URL'lerinde yalnızca kişiye özel rastgele jeton bulunur; isim/e-posta geçmez.
- **Kısıtlı veri klasörü:** Varsayılan `%ProgramData%\CryptonPhishSim` klasörüne yalnızca yönetici/SYSTEM/kullanıcı erişir.

---

## Hızlı başlangıç — güvenli bir kampanya nasıl yürütülür

1. **Ayarlar** sekmesi:
   - Kurum **SMTP** bilgilerini girin (sunucu, port, STARTTLS/SSL, kullanıcı, parola). Parola **DPAPI** ile
     mevcut Windows kullanıcısına özel şifrelenir.
   - **Temel adres** (`BaseUrl`) ve **dinleme adresi/port** girin. Bağlantı/piksel URL'leri bu adresle üretilir.
   - **Kurum alan adlarını** ve **holding şirketlerini** tanımlayın. Güvenlik önlemlerini kontrol edin.
   - **Ayarları kaydet.**
2. **Şablonlar** sekmesi: Yerleşik Türkçe şablonlardan birini seçin (kargo, BT parola, İK bordro, M365) veya
   yeni şablon oluşturun. **E-posta / sahte sayfa** önizlemelerini kontrol edin.
3. **Kampanyalar** sekmesi: **+ Yeni kampanya** ile oluşturun, şablonu seçin.
4. **Alıcılar** sekmesi: **CSV içe aktar** (sütunlar: `ad, e-posta, şirket, departman`). Allowlist durumu
   her satırda gösterilir.
5. **Gönderim** sekmesi:
   - Kampanyayı başlatmadan önce **yazılı yetkinizin** (yönetim/İK/hukuk) hazır olduğundan emin olun.
   - **Yerleşik takip sunucusunu başlatın** (veya sunucuda `CryptonPhishSim.exe --serve`).
   - İsterseniz kendinize **test gönderimi** yapın.
   - **Gönderimi başlatın.** Gönderim hız sınırına uyar.
6. **Raporlar** sekmesi: Huni, **şirket karşılaştırması**, departman kırılımı, tekrar eden riskli kişiler ve
   **tıklayan / veri giren** kişi listeleri. **Markdown/HTML rapor** ve **CSV listeleri** dışa aktarın.
   Dilerseniz tıklayan/veri giren kişilere **bilgilendirme/eğitim e-postası** gönderin.

### Sunucuyu ayrı çalıştırma

```
CryptonPhishSim.exe --serve --host 0.0.0.0 --port 8080
```

Uç noktalar: `/p/{jeton}.png` (piksel), `/img/{jeton}/l.png` (markalı başlık görseli), `/c/{jeton}`
(tıklama + sahte form), `/s/{jeton}` (form gönderimi → nötr sayfa), `/preview/{jeton}` (e-posta önizleme).
Kullanıcıların bilgilendirilmesi, testten sonra gönderilen **bilgilendirme/eğitim e-postası** ile yapılır
(Raporlar sekmesindeki "Bilgilendirme gönder").

---

## Metrikler

Kampanya ve kişi bazında: **Gönderildi, Teslim (en iyi çaba), Açıldı (piksel), Tıklandı (bağlantı),
Veri girildi (sahte form — parola YOK), Bildirildi** (elle/CSV ile) ve zaman damgaları. Pano: sayılar,
yüzdeler, huni, **şirket ve departman kırılımı**, tekrar eden kişiler, tıklamaya kadar geçen süre.

## Mail Analyzer ilişkisi

Testten sonra gönderilen bilgilendirme e-postası, e-postadaki kırmızı bayrakları (uyumsuz gönderen, şüpheli
bağlantı, aciliyet vb.) hatırlatır; bu ipuçları şablonda tanımlanır. Aynı aile araç olan **Crypton Mail Analyzer**
şüpheli e-postaları ayrıntılı çözer.

## Veri konumu

Varsayılan: `%ProgramData%\CryptonPhishSim`. `CRYPTON_PHISH_DATA_DIR` ortam değişkeniyle değiştirilebilir.
