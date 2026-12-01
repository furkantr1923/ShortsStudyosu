# Klip seçim motoru ("beyin")

> Bu belge algoritmanın **tasarımını** anlatır. Uygulama kodu (ağırlıklar, sözlükler, eşikler) kapalı kaynaktır.

## 1. Girdiler

| Sinyal | Kaynak | Çözünürlük |
|---|---|---|
| Kelimeler + zaman damgası + güven | faster-whisper (VAD + kelime hizalama) | kelime |
| Ses enerjisi | 16 kHz PCM → RMS (dB) | 10 Hz |
| Sahne/kamera kesmeleri | HSV histogram korelasyonu + kare farkı | 2–5 Hz |
| Hareket yoğunluğu ve merkezi | ardışık kare farkı | 2–5 Hz |
| Yüz izleri | YuNet + basit izleyici (konum/boyut eşleme) | 2–5 Hz |
| Ağız hareketi | yüz işaret noktalarından ağız bölgesi, normalize fark | 2–5 Hz |
| Gülümseme tepkisi | ağız genişliği / göz arası mesafe, **kişinin kendi medyanına göre** | 2–5 Hz |

Yüz verileri yalnızca **gözlemlenebilir görsel olaylar** (gülümseme, belirgin tepki) olarak kullanılır; psikolojik veya kişilik çıkarımı yapılmaz.

## 2. Cümle modeli

Kelimeler; noktalama, uzun duraklama veya aşırı uzunlukta (virgülde) cümlelere bölünür. Her cümle için öznitelikler:

- sözlük isabetleri: merak/hook, bilgi, duygu, mizah, tartışma, **olumsuz** (selamlama, reklam, sponsor, kapanış)
- soru / ünlem / sayı
- **bağlamı eksik açılış** ("Ve…", "Çünkü…", "Bu yüzden…") ve **gönderme yapan açılış** ("Bu…", "O…")
- **konu geçişi** ifadeleri ("Gelelim…", "Moving on…")
- konuşma hızı, önceki boşluk, ses yüksekliği (z-skor), dinamik, ASR güveni, gülümseme

Türkçenin eklemeli yapısı için sözlük eşleşmesi kök/ön ek üzerinden yapılır.

## 3. Aday üretimi

Her `(başlangıç cümlesi i, bitiş cümlesi j)` çifti, süre `[en kısa, en uzun]` aralığındaysa bir adaydır. Adaylar **her zaman cümle sınırında** başlar ve biter.

## 4. Puanlama

Yedi bileşen (0–1) içerik türüne göre ağırlıklandırılır:

```
ham = Σ ağırlık(tür, bileşen) × bileşen
    + güçlü bitiş ödülü − zayıf bitiş cezası
    × süre uygunluğu
    − olumsuz cümle cezaları − düşük ASR güveni cezası
puan = 100 · (1 − e^(−2x)) / (1 − e^(−2))     x = normalize(ham)
```

Yumuşak tavanlı kalibrasyon sayesinde en iyi adaylar 100'e yığılmaz, sıralama korunur.

**Anlam bütünlüğü** kuralları:

- tam cümleyle bitmiyorsa ceza
- soruyla bitiyorsa (cevapsız soru) büyük ceza
- bağlamı eksik başlıyorsa büyük ceza; gönderme yapıyorsa hafif ceza
- içinde konu geçişi varsa (iki ayrı konu) büyük ceza
- içinde uzun kopukluk varsa ceza
- soru içerde cevaplanıyorsa ödül
- ilk yarı ile ikinci yarının içerik kelimesi örtüşmesi (konu tutarlılığı)

## 5. İçerik türü

Konuşma oranı, yüz görünürlüğü, ortalama yüz sayısı, hareket ve dakikadaki kesme sayısından: `podcast · konuşma · eğitim · oyun · film · eğlence · belgesel`. Tür; bileşen ağırlıklarını, görsel puanın yorumunu ve otomatik altyazı stilini belirler.

## 6. Yerel dil modeli (isteğe bağlı)

Küçük modellerin "0–10 puan ver" cevapları tutarsızdır. Bunun yerine model iki **Evet/Hayır** sorusu alır (tek başına ilgi çeker mi? bağlamı tamam mı?) ve yalnızca bir sonraki kelimenin olasılıkları ölçülür:

```
oy = log P("Evet") − log P("Hayır")
```

Oylar video içinde z-skora çevrilir ve sezgisel puanla harmanlanır. Ağırlık model boyutuna göre ayarlanır (küçük model = zayıf hakem = düşük ağırlık).

Başlık üretiminde **dayanaklılık kontrolü** uygulanır: başlığın içerik kelimeleri konuşma metninde (Türkçe ünsüz yumuşaması dikkate alınarak) geçmiyorsa veya Türk alfabesi dışı karakter içeriyorsa başlık reddedilir. Özetler her zaman konuşma metninden çıkarılır.

## 7. Seçim ve tekrar engelleme

Adaylar puana göre sıralanır ve açgözlü seçilir. Bir aday reddedilir:

- daha önce seçilmiş bir klible **0,3 sn'den fazla** örtüşüyorsa (tek cümle bile paylaşılamaz)
- içerik kelimesi benzerliği (Jaccard) yüksekse
- puanı eşiğin altındaysa

Klip sayısı videonun uzunluğuna göre bir üst sınırla ve kalite eşiğiyle belirlenir; sabit sayı yoktur.

## 8. Klip planı

- **Doğal giriş/çıkış payları** (komşu cümlelere taşmadan)
- **Sessizlik kırpma:** cümle içi uzun boşluklar ve cümle arası çok uzun boşluklar kısaltılır; kısa doğal duraklamalara dokunulmaz
- **Hook (teaser):** klip içindeki en güçlü cümle ilk cümleden belirgin şekilde güçlüyse, tam ve bağımsız bir cümleyse ve 1,2–5,5 sn ise başa taşınır; ardından kısa bir beyaz flaş geçişle klip baştan başlar. Cümle yerinde de tekrar edildiği için anlam değişmez.
- **Vurgu kelimeleri:** sayılar, güçlü ifadeler ve ses enerjisi zirvesinde söylenen uzun içerik kelimeleri
