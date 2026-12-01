<div align="center">

<img src="assets/banner.png" alt="SHORTS STÜDYOSU" width="100%"/>

# SHORTS STÜDYOSU

**Uzun videoları yerel yapay zekâ ile analiz edip YouTube Shorts, TikTok ve Instagram Reels için<br/>dikey, altyazılı ve paylaşılmaya hazır kısa videolar üreten Windows masaüstü uygulaması.**

![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0078D6?logo=windows&logoColor=white)
![.NET](https://img.shields.io/badge/.NET-8%20WPF-512BD4?logo=dotnet&logoColor=white)
![Python](https://img.shields.io/badge/Python-3.12-3776AB?logo=python&logoColor=white)
![AI](https://img.shields.io/badge/AI-100%25%20yerel-2ea44f)
![Offline](https://img.shields.io/badge/internet-gerekmez*-555)
![License](https://img.shields.io/badge/lisans-tüm%20hakları%20saklıdır-lightgrey)

</div>

---

## İçindekiler

- [Ne yapar?](#ne-yapar)
- [Öne çıkanlar](#öne-çıkanlar)
- [Nasıl çalışır?](#nasıl-çalışır)
- [Klip seçim motoru ("beyin")](#klip-seçim-motoru-beyin)
- [Akıllı dikey kadraj](#akıllı-dikey-kadraj)
- [Altyazı motoru](#altyazı-motoru)
- [Ses işleme](#ses-işleme)
- [Donanım optimizasyonu](#donanım-optimizasyonu)
- [Yerel modeller](#yerel-modeller)
- [Çıktı yapısı](#çıktı-yapısı)
- [Proje yapısı](#proje-yapısı)
- [Test raporu](#test-raporu)
- [Yol haritası](#yol-haritası)
- [Lisans](#lisans)

---

## Ne yapar?

Bir podcast, röportaj, eğitim videosu ya da yayın kaydı verirsin; SHORTS STÜDYOSU videonun **tamamını** tarar, en güçlü anları bulur ve her biri için:

- 9:16 dikey kadrajda, **konuşan kişiyi takip eden** bir video,
- kelime kelime **senkron, vurgulu altyazı**,
- iyileştirilmiş ve sosyal medya standardına normalize edilmiş **ses**,
- **kapak görseli**, **başlık**, **alternatif başlıklar**, **açıklama** ve **hashtag**'ler,
- 0–100 arası **kalite puanı** ve puan dağılımı

üretir. Kullanıcı manuel kurgu yapmaz: videoyu seçer, sonuçları galeride izler, istediklerini dışa aktarır.

> Bütün analiz ve üretim **kullanıcının kendi bilgisayarında** yapılır. Ücretli API, bulut yapay zekâ veya abonelik yoktur. Video hiçbir yere gönderilmez.

---

## Öne çıkanlar

| | |
|---|---|
| 🧠 **Çok sinyalli klip seçimi** | Konuşma içeriği, ses enerjisi, yüz ifadesi, hareket, tempo ve anlam bütünlüğü birlikte değerlendirilir |
| 🎯 **Bağlam koruma** | Cümle ortasında kesmez; bağlamı eksik başlayan, cevapsız soruyla biten veya iki ayrı konuyu birleştiren klipleri cezalandırır |
| 🪝 **Hook sistemi** | Klibin en çarpıcı cümlesini başa kısa bir "teaser" olarak taşır — anlam değişmez, cümle yerinde de tekrar edilir |
| ♻️ **Tekrar engelleme** | Klipler tek bir cümleyi bile paylaşamaz; içerik benzerliği yüksek klipler elenir |
| 🎥 **Aktif konuşmacı takibi** | Ağız hareketinden konuşanı bulur, kamerayı yumuşak bir yay fiziğiyle kaydırır; kesmelerde anında geçer |
| 🪟 **Otomatik düzenler** | İki kişi aynı anda konuşuyorsa **split-screen**, oyun videolarında **yüz kamerası + oyun** düzeni |
| ✍️ **16 altyazı stili** | Kelime vurgusu, önemli kelime renklendirme, giriş animasyonu, akıllı emoji; içerik türüne göre otomatik stil |
| 🔊 **Ses iyileştirme** | Uğultu/dip ses filtresi, gerekirse gürültü azaltma, netlik, kompresyon, **iki geçişli −14 LUFS** loudness |
| ✂️ **Sessizlik kırpma** | Uzun boşlukları kısaltır; doğal nefes ve anlamlı duraklamaları korur |
| 🧾 **Doğrulanmış başlıklar** | Dil modelinin ürettiği başlık konuşmada geçmeyen veya Türkçe dışı kelime içeriyorsa reddedilir |
| ⏯️ **Duraklat / güvenli iptal / devam** | Her aşama önbelleğe alınır; iptal edilen işlem kaldığı yerden sürer, çıktı dosyaları asla yarım kalmaz |
| 📦 **Tek tık kurulum** | Python, FFmpeg ve VC++ çalışma zamanı pakete gömülü; kullanıcı hiçbir geliştirici aracı kurmaz |

---

## Nasıl çalışır?

```mermaid
flowchart LR
    A[🎞️ Uzun video<br/>dosya / klasör / bağlantı] --> B[Video bilgisi<br/>& disk kontrolü]
    B --> C[Ses ayrıştırma<br/>16 kHz]
    C --> D[Konuşma tanıma<br/>faster-whisper<br/>kelime zaman damgası]
    B --> E[Görsel analiz<br/>sahne kesmeleri • hareket<br/>yüz takibi • ağız hareketi]
    C --> F[Ses analizi<br/>enerji eğrisi • vurgular]
    D & E & F --> G{{🧠 Klip seçim motoru}}
    G --> H[Bağlam koruma<br/>hook • sessizlik planı]
    H --> I[Akıllı 9:16 kadraj<br/>konuşmacı takibi]
    I --> J[Render<br/>altyazı • efekt • ses iyileştirme]
    J --> K[Kapak • başlık<br/>açıklama • hashtag]
    K --> L[📱 YouTube Shorts<br/>TikTok • Reels]
```

Mimari iki katmanlıdır:

- **Arayüz (C# / WPF, .NET 8):** proje kuyruğu, işlem ekranı, kaynak izleme (CPU/RAM/GPU/VRAM), galeri, önizleme, karşılaştırma, model yönetimi ve ayarlar.
- **Yapay zekâ motoru (Python 3.12, gömülü):** arayüz motoru alt süreç olarak başlatır; motor ilerlemeyi satır satır JSON olaylarıyla bildirir. Duraklatma/iptal, proje klasöründeki bayrak dosyalarıyla yapılır — böylece motor çökse bile arayüz etkilenmez.

Ayrıntılar: [`docs/MIMARI.md`](docs/MIMARI.md)

---

## Klip seçim motoru ("beyin")

Video, cümlelere bölünür ve **her olası başlangıç–bitiş cümle çifti** bir aday klip olarak puanlanır (2 dakikalık bir videoda ~500 aday). Her aday yedi bileşenden puan alır:

| Bileşen | Neye bakar? |
|---|---|
| **Dikkat çekici giriş** | İlk cümlenin merak/şaşırtma gücü, soru/ünlem, sayılar, ilk 3 saniyenin ses enerjisi; bağlamı eksik açılış cezası |
| **İlginçlik** | Klip içindeki en güçlü cümlelerin yoğunluğu |
| **Duygu / tepki** | Duygu ve mizah ifadeleri, ses dinamiği, kişinin **kendi ortalamasına göre** gülümseme tepkisi |
| **Bilgi değeri** | Açıklayıcı ifadeler, sayılar, neden–sonuç kalıpları |
| **Anlam bütünlüğü** | Tam cümleyle bitiş, cevapsız soru, konu geçişi, içteki uzun kopukluk, konu tutarlılığı |
| **Görsel** | Yüz görünürlüğü, hareket yoğunluğu (içerik türüne göre farklı yorumlanır) |
| **Tempo** | Konuşma yoğunluğu ve hızı |

Ağırlıklar **içerik türüne göre** (podcast, eğitim, oyun, film, eğlence…) otomatik değişir. Giriş/selamlama, reklam/sponsor ve kapanış bölümleri tespit edilip cezalandırılır. Sabit klip sayısı yoktur: videonun uzunluğuna ve bulunan bölümlerin kalitesine göre karar verilir; **kalitesiz klip üretmek yerine klip üretmemeyi** seçebilir.

İsteğe bağlı yerel dil modeli (Qwen2.5) adayları ikinci kez değerlendirir: model "Evet/Hayır" sorularına verdiği **olasılıklarla** oylar (küçük modellerde serbest puanlamadan çok daha tutarlı) ve oyu video içinde göreli normalize edilir.

**Gerçek test çıktısı** — 2 dakikalık Türkçe iki kişilik podcast, 520 aday, 47 cümle:

| Klip | Puan | Giriş | İlginçlik | Duygu | Bilgi | Bütünlük | Görsel | Tempo |
|---|:-:|:-:|:-:|:-:|:-:|:-:|:-:|:-:|
| Ahtapotların üç kalbi | **90** | 43 | 83 | 79 | 53 | 100 | 84 | 96 |
| Uzayda gözyaşı (hook'lu) | **91** | 59 | 83 | 71 | 68 | 100 | 83 | 94 |
| Sabah yürüyüşü ve odak | **98** | 84 | 87 | 53 | 82 | 100 | 82 | 95 |

Giriş sohbeti, sponsor arası ve kapanış **seçilmedi**; her klip tek bir konuyu kapsıyor ve doğal sınırlarda başlayıp bitiyor.

> Kalite puanı tahmini kalite ve etkileşim potansiyelidir — **viral olma garantisi değildir.**

Ayrıntılar: [`docs/BEYIN.md`](docs/BEYIN.md)

---

## Akıllı dikey kadraj

- **Aktif konuşmacı:** YuNet yüz algılayıcı + yüz izleme; ağız bölgesindeki hareketten konuşan kişi bulunur. Histerezis sayesinde kamera konuşmacılar arasında sürekli zıplamaz (en az ~1,2 sn kalır).
- **Yumuşak kamera:** ölü bölge + kritik sönümlü yay modeli; alt-piksel hassas kırpma ile titreşimsiz hareket. Kamera kesmelerinde anında geçiş.
- **Düzenler:** tek kadraj · iki konuşmacı yan yana sığıyorsa ortak kadraj · sığmıyorsa ve ikisi de konuşuyorsa **split-screen** (altyazı iki panelin birleşim çizgisine oturur, yüzleri kapatmaz) · köşede sabit yüz kamerası + yüksek hareket varsa **oyun düzeni**.
- Yüz yoksa hareket merkezine yönelir; kaynak zaten dikeyse kırpmaz. Düşük çözünürlüklü kaynakta gereksiz yapay büyütme yapmaz (720×1280'e iner).

---

## Altyazı motoru

<img src="assets/altyazi_stilleri.png" alt="16 altyazı stili" width="100%"/>

- **Kelime bazlı senkron:** konuşulan kelime anlık vurgulanır; önemli kelimeler (sayılar, güçlü ifadeler, yüksek enerjiyle söylenenler) ayrı renkte.
- **Satır optimizasyonu:** stile göre kelime/karakter sınırı, dengeli iki satır, uzun kelimede otomatik küçültme, Türkçe büyük harf kuralları (i → İ, ı → I).
- **Platform güvenli alanı:** YouTube, TikTok ve Reels arayüz öğelerine göre farklı konum ve genişlik.
- **Akıllı emoji:** yalnızca uygun kelimelerde, aynı emoji tekrar edilmeden ve en az 3 sn arayla.
- 16 stil; içerik türüne göre otomatik seçim; galeriden tek tıkla stil değiştirme.

---

## Ses işleme

Uğultu/dip ses filtresi → **ölçülen gürültü seviyesine göre** gerekiyorsa hafif gürültü azaltma → konuşma netliği → hafif kompresyon → **iki geçişli loudness normalizasyonu (−14 LUFS, −1,5 dBTP)**. Parça birleşimlerinde tık sesi olmaması için mikro geçişler. Müzik veya ses efekti eklenmez; orijinal ses karakteri korunur.

---

## Donanım optimizasyonu

Hedef sistem: **Intel i7-10750H · 16 GB RAM · NVIDIA GTX 1650 (4 GB VRAM)**

- Modeller **int8** nicemlemeyle çalışır; GPU'da `int8_float16` (4 GB VRAM'e sığar).
- Modeller **sırayla** yüklenir ve iş bitince bellekten atılır (konuşma tanıma → görsel analiz → dil modeli).
- Boş VRAM yetersizse veya GPU hata verirse otomatik **CPU'ya düşer**; NVENC kodlayıcı gerçek deneme kodlamasıyla doğrulanır, olmazsa x264.
- Kareler **akıllı örneklemeyle** analiz edilir (video uzunluğuna göre 2–5 kare/sn, 640 px).
- Motor **düşük öncelikli** süreçte ve çekirdeklerin bir kısmı boş bırakılarak çalışır; bilgisayar kullanılabilir kalır.
- Disk alanı işlem öncesi kontrol edilir; geçici dosyalar otomatik temizlenir.

---

## Yerel modeller

İlk kurulumda uygulama içinden indirilir; yarıda kalan indirme **kaldığı yerden devam eder**.

| Model | Boyut | Görev |
|---|---|---|
| Whisper Small (faster-whisper) | 465 MB | Konuşma tanıma — varsayılan |
| Whisper Medium / Large-v3 Turbo | 1,5 GB | Daha yüksek doğruluk |
| Qwen2.5 1.5B / 3B Instruct (int8) | 1,6 / 3,1 GB | Başlık önerisi ve ikinci görüş — isteğe bağlı |
| YuNet | 0,2 MB | Yüz algılama — pakete gömülü |
| cuBLAS + cuDNN (CUDA 12) | ~1,25 GB | GPU hızlandırma — isteğe bağlı |

\* İnternet yalnızca ilk model indirmeleri, isteğe bağlı bağlantıdan içe aktarma ve isteğe bağlı stok B-roll (Pexels) için gerekir.

---

## Çıktı yapısı

```
SHORTS_STUDYOSU_OUTPUT/
└── Proje Adı/
    ├── YOUTUBE_SHORTS/
    │   └── 01_Uzayda ağlarsanız gözyaşlarınız aşağı akmaz/
    │       ├── Uzayda ağlarsanız gözyaşlarınız aşağı akmaz.mp4   (1080×1920 · H.264 · AAC 48 kHz)
    │       ├── kapak.jpg
    │       ├── başlık_ve_açıklama.txt
    │       ├── hashtagler.txt
    │       └── kaynaklar_ve_lisans.txt   (B-roll kullanıldıysa)
    ├── TIKTOK/
    └── INSTAGRAM_REELS/
```

Her platform için ayrı FPS sınırı, bit hızı, güvenli alan ve metadata. Filigran eklenmez.

---

## Proje yapısı

```
src/
├── app/                      C# WPF arayüz (.NET 8)               ← bu depoda
├── engine/
│   ├── main.py               komut satırı girişi / olay akışı     ← bu depoda
│   └── ss/
│       ├── util.py           olaylar, duraklat/iptal, atomik yazma ← bu depoda
│       ├── hw.py             GPU/VRAM tespiti, cihaz & kodlayıcı  ← bu depoda
│       ├── media.py          video bilgisi, ses çıkarma           ← bu depoda
│       ├── models.py         model kaydı, devam eden indirici     ← bu depoda
│       ├── audio.py          enerji eğrisi, vurgu tespiti         ← bu depoda
│       ├── asr.py            konuşma tanıma                       🔒
│       ├── vision.py         sahne, yüz takibi, ağız hareketi      🔒
│       ├── brain.py          klip seçim motoru                    🔒
│       ├── framing.py        akıllı dikey kadraj                  🔒
│       ├── captions.py       altyazı motoru (16 stil)              🔒
│       ├── render.py         render & ses iyileştirme             🔒
│       ├── llm.py · meta.py · thumb.py · broll.py · pipeline.py · textproc.py  🔒
└── runtime/                  gömülü Python 3.12 + FFmpeg (yalnızca kurulum paketinde)
```

🔒 işaretli modüller (motorun çekirdeği, ~2.500 satır) **kapalı kaynaktır** ve bu depoda yayınlanmaz. Bu depodaki kod; mimariyi, arayüzü ve altyapı katmanını göstermek içindir.

---

## Test raporu

Gerçek video dosyalarıyla uçtan uca test edildi. Ayrıntılar: [`docs/TEST_RAPORU.md`](docs/TEST_RAPORU.md)

| Test | Sonuç |
|---|:-:|
| Türkçe iki kişilik podcast: analiz → seçim → render → 3 platforma dışa aktarma | ✅ |
| İngilizce video: otomatik dil algılama, İngilizce altyazı | ✅ |
| Windows paketi (gömülü Python + Windows FFmpeg) ile tam analiz ve render | ✅ ¹ |
| Setup.exe kurulum ve temiz kaldırma | ✅ ¹ |
| Duraklat / devam ettir | ✅ |
| Güvenli iptal → yeniden başlatınca kaldığı yerden devam | ✅ |
| Yarıda kesilen model indirmesinin devamı (bayt düzeyinde doğrulama) | ✅ |
| Loudness (−14 LUFS hedef) | ✅ −13,1 LUFS |
| Türkçe karakterler (altyazı, kapak, dosya adları) | ✅ |
| NVIDIA GPU (CUDA / NVENC) hızlandırma | ⏳ gerçek donanımda doğrulanacak |

¹ Windows ikilileri Wine 11 üzerinde çalıştırılarak test edildi.

---

## Yol haritası

- [ ] GTX 1650 üzerinde GPU performans ölçümleri
- [ ] Konuşmacı ayrımı (diarization) ile daha isabetli split-screen
- [ ] Zaman çizelgesi üzerinde klip sınırlarını elle ince ayar
- [ ] Altyazı metnini galeriden düzenleme
- [ ] Toplu proje dışa aktarma raporu

---

## Lisans

**© 2026 Furkan Baykal — Tüm hakları saklıdır.**

Bu depo yalnızca projeyi tanıtmak amacıyla yayınlanmıştır. Kodun kopyalanması, dağıtılması veya ticari kullanımı yazılı izin olmadan yasaktır. Ayrıntılar: [`LICENSE`](LICENSE)

Kullanılan üçüncü taraf bileşenler ve lisansları: [`docs/UCUNCU_TARAF.md`](docs/UCUNCU_TARAF.md)

<div align="center">
<sub>Geliştirici: <b>Furkan Baykal</b> · Yazılım Mühendisi</sub>
</div>
