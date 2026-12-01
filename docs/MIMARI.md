# Mimari

## Genel bakış

```mermaid
flowchart TB
    subgraph UI["Arayüz — C# WPF (.NET 8, self-contained)"]
        Q[İşlem kuyruğu] --> R[EngineRun<br/>alt süreç yöneticisi]
        R --> P[İşlem ekranı<br/>ilerleme • kalan süre]
        M[SysMon<br/>CPU/RAM: Win32 API<br/>GPU/VRAM: nvidia-smi] --> P
        G[Galeri • önizleme • karşılaştırma]
        MD[Model yönetimi / ilk kurulum]
    end
    subgraph ENG["Yapay zekâ motoru — gömülü Python 3.12"]
        CLI[main.py] --> PL[pipeline]
        PL --> ASR[asr] & VIS[vision] & AUD[audio]
        ASR & VIS & AUD --> BR[brain]
        BR --> FR[framing] --> RD[render]
        RD --> CAP[captions]
        BR --> MT[meta / thumb]
    end
    R -- "argümanlar" --> CLI
    CLI -- "stdout: JSON olay satırları" --> R
    R -- "ctrl/pause.flag • cancel.flag" --> PL
    RD --> FF[(FFmpeg)]
    PL --> FS[(Proje klasörü<br/>cache/ • clips/)]
```

## Neden iki süreç?

| Karar | Gerekçe |
|---|---|
| Arayüz ve motor ayrı süreç | Model belleği arayüzden yalıtılır; motor çökse bile arayüz açık kalır, hata kullanıcıya Türkçe gösterilir |
| JSON satır protokolü | Dil bağımsız, hata ayıklaması kolay, her olay kendi başına anlamlı (`stage`, `progress`, `log`, `clip`, `error`, `done`) |
| Bayrak dosyalarıyla kontrol | Duraklat/iptal için soket veya pipe gerekmez; motor her kare grubunda ve her aşama arasında bayrakları kontrol eder |
| Düşük öncelikli süreç | Uzun analiz sırasında bilgisayar akıcı kalır |

## Olay protokolü (örnek)

```json
{"ev": "stage", "key": "asr", "title": "Konuşma tanınıyor (yerel yapay zekâ)", "index": 3, "total": 7}
{"ev": "progress", "stage_pct": 42.0, "pct": 31.5, "eta": 184, "elapsed": 85, "processed": 51}
{"ev": "log", "msg": "520 aday bölüm puanlandı"}
{"ev": "clip", "id": "klip_02", "title": "…", "score": 91, "preview": "…\\onizleme.mp4", "cover": "…\\kapak.jpg"}
{"ev": "done", "clips": 3}
```

Genel ilerleme yüzdesi aşama ağırlıklarından hesaplanır; kalan süre, duraklatılan süre çıkarılarak tahmin edilir.

## Kaldığı yerden devam

Her aşamanın çıktısı proje klasörüne yazılır:

```
<proje>/
├── project.json          kaynak, ayarlar, durum (new / analyzing / done / cancelled / error)
├── cache/
│   ├── info.json         video bilgisi + kaynak imzası (boyut + değişiklik zamanı)
│   ├── energy.npy        10 Hz ses enerji eğrisi
│   ├── transcript.json   kelime zaman damgalı döküm
│   ├── vision.json       örnek kareler: kesmeler, hareket, yüz izleri
│   └── analysis.json     seçilen klipler ve planları
└── clips/klip_NN/        onizleme.mp4 • kapak.jpg • clip.json
```

- Tamamlanmış aşamalar tekrar çalıştırılmaz. Kaynak video değişmişse (imza farklı) önbellek temizlenir.
- JSON dosyaları **atomik** yazılır (geçici dosya + yeniden adlandırma).
- Videolar önce `.part.mp4` olarak üretilir, bitince yeniden adlandırılır — iptal veya çökme yarım dosya bırakmaz.

## Hata yönetimi

- Her hata yakalanır; kullanıcıya anlaşılır Türkçe mesaj, teknik ayrıntı yerel kayıt dosyasına.
- **Sınırlı** yeniden deneme: GPU → CPU (konuşma tanıma, dil modeli), NVENC → x264 (kodlama), YuNet → Haar (yüz algılama), dil modeli → kural tabanlı yöntem. Sonsuz döngü yok.
- Bir klibin üretim hatası diğer klipleri, bir videonun hatası kuyruktaki diğer videoları durdurmaz.

## Paketleme

| Bileşen | Nasıl |
|---|---|
| Arayüz | `dotnet publish` self-contained win-x64 (kullanıcıda .NET kurulu olmasına gerek yok) |
| Python | Resmî embeddable Python 3.12 + `win_amd64` paketleri doğrudan `site-packages`'a açılır |
| VC++ çalışma zamanı | `python.exe` yanına gömülü (sistemde kurulu olması gerekmez) |
| FFmpeg | Windows statik derlemesi (x264, NVENC, libass) |
| Kurulum | NSIS — yönetici izni istemez, `%LOCALAPPDATA%\Programs` altına kurar, temiz kaldırma |
| Kullanıcı verisi | `%LOCALAPPDATA%\ShortsStudyosu` — modeller, projeler, ayarlar, kayıtlar |
