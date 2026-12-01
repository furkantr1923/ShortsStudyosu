# Test raporu — v1.0

Test ortamı: Linux (2 çekirdek, 8 GB RAM, GPU yok) ve Windows ikilileri için Wine 11.
Test videoları: gerçek yüz videolarından kurgulanmış 16:9 iki kişilik "podcast" (kamera kesmeli; geniş çekim + yakın planlar) ve yerel TTS ile seslendirilmiş Türkçe (127 sn) ve İngilizce (63 sn) senaryolar. Senaryolar bilerek giriş sohbeti, sponsor arası, kapanış, uzun sessizlik ve konu geçişleri içerir.

## Uçtan uca

| # | Senaryo | Beklenen | Sonuç |
|---|---|---|---|
| 1 | Türkçe podcast analizi (kural tabanlı) | Giriş, sponsor ve kapanış seçilmez; her klip tek konu | ✅ 3 klip (90, 91, 98) — hepsi tek konu, doğal sınırlarda |
| 2 | Türkçe podcast + yerel dil modeli | Başlık doğrulaması hatalı başlıkları reddeder | ✅ "…Yoxdur" (Azerice), "…不下落" (Çince) içeren başlıklar reddedildi |
| 3 | İngilizce podcast | Dil otomatik algılanır; "Moving on" konu geçişi bölünmez | ✅ 2 klip, iki ayrı konu ayrı kliplerde |
| 4 | 3 platforma dışa aktarma | Klasör yapısı, metinler, kapak | ✅ 1080×1920, H.264 High, AAC 48 kHz; kaynak FPS korunur (Reels en fazla 30 fps) |
| 5 | Loudness | −14 LUFS hedef | ✅ −13,1 LUFS, tepe sınırlı |
| 6 | Altyazı stili değiştirme (yeniden üretim) | Yalnızca seçilen klip yeniden üretilir | ✅ |
| 7 | Split-screen | İki konuşmacı + altyazı birleşim çizgisinde | ✅ |
| 8 | Türkçe karakter | Altyazı, kapak, klasör ve dosya adları | ✅ |

## Dayanıklılık

| # | Senaryo | Sonuç |
|---|---|---|
| 9 | Duraklat → 12 sn bekle → devam | ✅ Duraklatma süresince ilerleme olayı yok; devam sonrası normal |
| 10 | Render sırasında güvenli iptal | ✅ Durum `cancelled`, yarım video dosyası kalmadı |
| 11 | İptal sonrası yeniden başlatma | ✅ Konuşma tanıma ve görsel analiz önbellekten atlandı |
| 12 | Model indirmesini 273 MB'ta kesip yeniden başlatma | ✅ Kaldığı yerden devam; dosya orijinalle bayt düzeyinde aynı |
| 13 | GPU kütüphanesi yokken GPU seçimi | ✅ CPU'ya düştü |
| 14 | NVENC yokken kodlama | ✅ x264'e düştü |

## Windows paketi (Wine 11)

| # | Senaryo | Sonuç |
|---|---|---|
| 15 | Gömülü Python 3.12 ile tüm yapay zekâ kütüphanelerinin yüklenmesi | ✅ |
| 16 | Windows FFmpeg + Windows Python ile tam analiz ve render (İngilizce video) | ✅ 2 klip |
| 17 | Setup.exe sessiz kurulum → motor çalıştırma → sessiz kaldırma | ✅ Kurulum klasörü tamamen silindi |

## Performans (referans: 2 çekirdekli test sunucusu, GPU yok)

| Aşama | 127 sn video |
|---|---|
| Konuşma tanıma (Whisper Small, CPU int8) | ~45 sn |
| Görsel analiz (5 kare/sn) | ~15 sn |
| Klip seçimi (520 aday) | < 2 sn |
| Klip başına render (~30 sn, 1080×1920) | ~35 sn |
| **Toplam (3 klip)** | **~2 dk 40 sn** |

6 çekirdekli i7-10750H'de CPU süreleri belirgin şekilde daha kısa olacaktır; GPU paketiyle konuşma tanıma çok daha hızlıdır.

## Henüz doğrulanmayanlar

- NVIDIA GPU (CUDA konuşma tanıma, NVENC kodlama) — test ortamında GPU yok
- Arayüzün gerçek Windows üzerinde etkileşimli testi — Wine'ın WPF metin çizimi desteği yetersiz
- Pexels B-roll indirme yolu — API anahtarı gerektirir (varsayılan kapalı)
