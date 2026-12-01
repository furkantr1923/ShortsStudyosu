using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Win32;

namespace ShortsStudyosu;

public record Opt(string Id, string Name) { public override string ToString() => Name; }

public partial class MainWindow : Window
{
    static readonly string[] VideoExt = { ".mp4", ".mkv", ".mov", ".avi", ".webm", ".m4v", ".flv", ".wmv", ".ts", ".mts", ".m2ts", ".mpg", ".mpeg", ".3gp" };
    static readonly Opt[] Styles = {
        new("auto", "Otomatik (içeriğe göre)"), new("dinamik", "Dinamik"), new("kalin", "Kalın Vurgu"),
        new("podcast", "Podcast"), new("minimal", "Minimalist"), new("modern", "Modern Sosyal Medya"),
        new("vurgu", "Vurgu Kelimeli"), new("animasyonlu", "Animasyonlu (kelime kelime)"), new("emoji", "Emoji Destekli"),
        new("neon", "Neon"), new("klasik", "Klasik Altyazı"), new("kutulu", "Kutulu"), new("ates", "Ateş (turuncu)"),
        new("daktilo", "Daktilo"), new("tek_kelime", "Tek Kelime Dev"), new("haber", "Haber Bandı"), new("pastel", "Pastel") };

    readonly ObservableCollection<QueueItem> _queue = new();
    readonly ObservableCollection<ProjectInfo> _projects = new();
    readonly ObservableCollection<ClipItem> _clips = new();
    readonly ObservableCollection<ModelItem> _models = new();
    readonly SysMon _mon = new();
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1.5) };
    EngineRun _current;           // kuyruktaki ana işlem
    string _currentCtrl;          // pause/cancel bayrak klasörü
    bool _queueRunning;
    int _clipsThisRun;
    JsonObject _settings;

    public MainWindow()
    {
        InitializeComponent();
        QueueList.ItemsSource = _queue;
        ProjectList.ItemsSource = _projects;
        ClipList.ItemsSource = _clips;
        ModelList.ItemsSource = _models;
        StylePick.ItemsSource = Styles.Skip(1).ToArray();
        StylePick.SelectedIndex = 0;
        _timer.Tick += (_, _) => UpdateResources();
    }

    // ------------------------------------------------------------ başlangıç
    async void OnLoaded(object s, RoutedEventArgs e)
    {
        Directory.CreateDirectory(Paths.Projects);
        LoadSettingsUi();
        LoadProjects();
        _timer.Start();
        await RefreshSysInfo(firstRun: true);
    }

    void OnClosing(object s, System.ComponentModel.CancelEventArgs e)
    {
        if (_current != null)
        {
            var r = MessageBox.Show("Devam eden bir işlem var. Kapatırsan işlem durdurulur; daha sonra kaldığı yerden devam ettirebilirsin.\n\nKapatılsın mı?",
                "SHORTS STÜDYOSU", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (r != MessageBoxResult.Yes) { e.Cancel = true; return; }
            try { if (_currentCtrl != null) File.WriteAllText(Path.Combine(_currentCtrl, "cancel.flag"), "1"); } catch { }
            Thread.Sleep(800);
            _current?.Kill();
        }
        foreach (var m in _downloads.Values) m.Kill();
    }

    async Task RefreshSysInfo(bool firstRun = false)
    {
        try
        {
            var evs = await EngineRun.RunOnce("sysinfo");
            var si = evs.FirstOrDefault(x => (string)x["ev"] == "sysinfo");
            if (si == null)
            {
                SysText.Text = ModelSys.Text = "Yapay zekâ motoru başlatılamadı. Uygulamayı yeniden kurmayı deneyin.";
                return;
            }
            string gpu = (string)si["gpu"];
            bool cudaLibs = (bool)si["cuda_libs"];
            string enc = (string)si["encoder"] == "h264_nvenc" ? "NVIDIA NVENC (GPU)" : "x264 (CPU)";
            var txt = $"İşlemci: {(int)si["cpu_threads"]} iş parçacığı · RAM: {(int)si["ram_total"] / 1024.0:0.0} GB\n" +
                      $"Ekran kartı: {(gpu ?? "NVIDIA GPU bulunamadı")}{(gpu != null ? $" · {(int)si["vram_total"]} MB VRAM" : "")}\n" +
                      $"Video kodlayıcı: {enc}\n" +
                      $"Yapay zekâ cihazı: {(gpu != null && cudaLibs ? "GPU (CUDA) + CPU yedek" : gpu != null ? "CPU (GPU için 'GPU hızlandırma paketi'ni indir)" : "CPU")}";
            SysText.Text = ModelSys.Text = txt;
            _models.Clear();
            foreach (JsonObject m in si["models"] as JsonArray)
                _models.Add(new ModelItem { Id = (string)m["id"], Title = (string)m["title"], Desc = (string)m["desc"], SizeMb = (int)m["size_mb"], Installed = (bool)m["installed"] });
            if (firstRun && !_models.Any(m => m.Id.StartsWith("whisper") && m.Installed))
            {
                NavModels.IsChecked = true;
                var r = MessageBox.Show("İlk kurulum: Konuşma tanıma modeli (Whisper Small, 465 MB) gerekli.\n\nŞimdi indirilsin mi? (İnternet gerekir, yalnızca bir kez)",
                    "SHORTS STÜDYOSU — İlk kurulum", MessageBoxButton.YesNo, MessageBoxImage.Information);
                if (r == MessageBoxResult.Yes) StartDownload(_models.First(m => m.Id == "whisper-small"));
            }
        }
        catch (Exception ex)
        {
            SysText.Text = ModelSys.Text = "Motor başlatılamadı: " + ex.Message;
        }
    }

    void UpdateResources()
    {
        _mon.Sample();
        string cpu = $"{_mon.Cpu:0}%", ram = $"{_mon.RamUsedGb:0.0} / {_mon.RamTotalGb:0.0} GB";
        string gpu = _mon.Gpu >= 0 ? $"{_mon.Gpu:0}%" : "—", vram = _mon.Gpu >= 0 ? $"{_mon.VramUsed / 1024:0.0} / {_mon.VramTotal / 1024:0.0} GB" : "—";
        ResCpu.Text = cpu; ResRam.Text = ram; ResGpu.Text = gpu; ResVram.Text = vram;
        SideCpu.Text = "CPU: " + cpu; SideRam.Text = "RAM: " + ram; SideGpu.Text = "GPU: " + gpu + (_mon.Gpu >= 0 ? " · VRAM " + vram : "");
        StatQueue.Text = _queue.Count(q => q.Status == "Bekliyor" || q.Status.StartsWith("İşleniyor")).ToString();
    }

    // ------------------------------------------------------------ gezinme
    void Nav_Checked(object s, RoutedEventArgs e)
    {
        if (PageHome == null) return;
        var tag = (string)((RadioButton)s).Tag;
        PageHome.Visibility = tag == "Home" ? Visibility.Visible : Visibility.Collapsed;
        PageWork.Visibility = tag == "Work" ? Visibility.Visible : Visibility.Collapsed;
        PageGallery.Visibility = tag == "Gallery" ? Visibility.Visible : Visibility.Collapsed;
        PageModels.Visibility = tag == "Models" ? Visibility.Visible : Visibility.Collapsed;
        PageSettings.Visibility = tag == "Settings" ? Visibility.Visible : Visibility.Collapsed;
        if (tag != "Gallery") { try { Player.Stop(); } catch { } }
        if (tag == "Gallery" && GalleryProject.SelectedItem == null) RefreshGalleryProjects();
    }

    // ------------------------------------------------------------ içe aktarma
    void DropZone_DragOver(object s, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    void DropZone_Drop(object s, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] paths) AddPaths(paths);
    }

    void PickFiles_Click(object s, RoutedEventArgs e)
    {
        var d = new OpenFileDialog { Multiselect = true, Title = "Video seç", Filter = "Videolar|" + string.Join(";", VideoExt.Select(x => "*" + x)) + "|Tüm dosyalar|*.*" };
        if (d.ShowDialog(this) == true) AddPaths(d.FileNames);
    }

    void PickFolder_Click(object s, RoutedEventArgs e)
    {
        var d = new OpenFolderDialog { Title = "Video klasörü seç" };
        if (d.ShowDialog(this) == true) AddPaths(new[] { d.FolderName });
    }

    void AddUrl_Click(object s, RoutedEventArgs e)
    {
        var u = UrlBox.Text.Trim();
        if (!u.StartsWith("http", StringComparison.OrdinalIgnoreCase)) { MessageBox.Show("Geçerli bir bağlantı gir.", "SHORTS STÜDYOSU"); return; }
        _queue.Add(new QueueItem { Source = u, IsUrl = true });
        UrlBox.Text = "";
        RunQueue();
    }

    void AddPaths(IEnumerable<string> paths)
    {
        int n = 0;
        foreach (var p in paths)
        {
            IEnumerable<string> files = Directory.Exists(p)
                ? Directory.EnumerateFiles(p, "*.*", SearchOption.AllDirectories).Where(f => VideoExt.Contains(Path.GetExtension(f).ToLowerInvariant()))
                : new[] { p };
            foreach (var f in files)
            {
                if (!File.Exists(f) || !VideoExt.Contains(Path.GetExtension(f).ToLowerInvariant())) continue;
                _queue.Add(new QueueItem { Source = f }); n++;
            }
        }
        if (n == 0) MessageBox.Show("Desteklenen video dosyası bulunamadı.", "SHORTS STÜDYOSU");
        else RunQueue();
    }

    void ClearQueue_Click(object s, RoutedEventArgs e)
    {
        foreach (var q in _queue.Where(q => q.Status == "Bekliyor" || q.Status.StartsWith("Tamam") || q.Status.StartsWith("Hata") || q.Status.StartsWith("İptal")).ToList()) _queue.Remove(q);
    }

    // ------------------------------------------------------------ kuyruk
    static string NewProjectDir(string name)
    {
        var safe = string.Concat(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
        if (safe.Length > 40) safe = safe[..40];
        var dir = Path.Combine(Paths.Projects, DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_" + safe);
        Directory.CreateDirectory(dir);
        return dir;
    }

    static void WriteProject(string dir, string name, string source, JsonObject settings)
    {
        var o = new JsonObject { ["id"] = Path.GetFileName(dir), ["name"] = name, ["source"] = source, ["status"] = "new",
            ["created"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm"), ["settings"] = JsonNode.Parse(settings.ToJsonString()) };
        File.WriteAllText(Path.Combine(dir, "project.json"), o.ToJsonString());
    }

    async void RunQueue()
    {
        if (_queueRunning) return;
        _queueRunning = true;
        NavWork.IsChecked = true;
        try
        {
            while (true)
            {
                var item = _queue.FirstOrDefault(q => q.Status == "Bekliyor");
                if (item == null) break;
                try
                {
                    if (item.IsUrl)
                    {
                        item.Status = "İşleniyor · indiriliyor";
                        Directory.CreateDirectory(Paths.Downloads);
                        var ctrl = Path.Combine(Paths.Data, "ctrl_url");
                        var (code, evs) = await RunTracked($"import-url {EngineRun.Q(item.Source)} --out {EngineRun.Q(Paths.Downloads)} --ctrl {EngineRun.Q(ctrl)}", ctrl, "Bağlantıdan indiriliyor");
                        var done = evs.LastOrDefault(x => (string)x["ev"] == "done");
                        if (code != 0 || done == null) { item.Status = code == 2 ? "İptal edildi" : "Hata: " + ErrorOf(evs); continue; }
                        item.Source = (string)done["path"];
                        item.IsUrl = false;
                    }
                    if (item.ProjectDir == null)
                    {
                        var name = Path.GetFileNameWithoutExtension(item.Source);
                        item.ProjectDir = NewProjectDir(name);
                        WriteProject(item.ProjectDir, name, item.Source, _settings);
                    }
                    item.Status = "İşleniyor";
                    _clipsThisRun = 0;
                    var (c2, evs2) = await RunTracked($"analyze {EngineRun.Q(item.ProjectDir)}", Path.Combine(item.ProjectDir, "ctrl"), Path.GetFileName(item.Source));
                    var d2 = evs2.LastOrDefault(x => (string)x["ev"] == "done");
                    item.Status = c2 == 0 && d2 != null ? $"Tamamlandı · {(int?)d2["clips"] ?? 0} klip" : c2 == 2 ? "İptal edildi (devam ettirilebilir)" : "Hata: " + ErrorOf(evs2);
                }
                catch (Exception ex) { item.Status = "Hata: " + ex.Message; }   // bir videonun hatası kuyruğu durdurmaz
                LoadProjects();
            }
        }
        finally
        {
            _queueRunning = false;
            WorkName.Text = "Şu an çalışan işlem yok";
            SetWorkButtons(false);
            LoadProjects();
            RefreshGalleryProjects();
        }
    }

    static string ErrorOf(List<JsonObject> evs) => (string)evs.LastOrDefault(x => (string)x["ev"] == "error")?["message"] ?? "Bilinmeyen hata (kayıt dosyasına bakın)";

    Task<(int, List<JsonObject>)> RunTracked(string args, string ctrl, string title)
    {
        var tcs = new TaskCompletionSource<(int, List<JsonObject>)>();
        var evs = new List<JsonObject>();
        var r = new EngineRun();
        _current = r; _currentCtrl = ctrl;
        WorkName.Text = title; WorkStage.Text = "Başlatılıyor…"; WorkBar.Value = 0; WorkPct.Text = "%0"; WorkEta.Text = "—"; WorkProcessed.Text = "—"; WorkClips.Text = "0";
        LogList.Items.Clear();
        SetWorkButtons(true);
        r.Event += o => { lock (evs) evs.Add(o); Dispatcher.BeginInvoke(() => OnEngineEvent(o)); };
        r.Exited += code => Dispatcher.BeginInvoke(() =>
        {
            _current = null; _currentCtrl = null;
            SetWorkButtons(false);
            if (code != 0 && code != 2 && !evs.Any(x => (string)x["ev"] == "error"))
                Log("Motor beklenmedik şekilde kapandı. " + r.Stderr.ToString().Split('\n').LastOrDefault(l => l.Trim().Length > 0));
            tcs.TrySetResult((code, evs));
        });
        try { r.Start(args); }
        catch (Exception ex) { _current = null; SetWorkButtons(false); Log(ex.Message); tcs.TrySetResult((1, evs)); }
        return tcs.Task;
    }

    void OnEngineEvent(JsonObject o)
    {
        switch ((string)o["ev"])
        {
            case "stage":
                WorkStage.Text = $"Aşama {(int)o["index"]}/{(int)o["total"]}: {(string)o["title"]}";
                Log("" + (string)o["title"]);
                break;
            case "progress":
                double pct = (double)o["pct"];
                WorkBar.Value = pct; WorkPct.Text = $"%{pct:0}";
                var eta = o["eta"]; WorkEta.Text = eta == null ? "hesaplanıyor…" : Util.Fmt((double)eta);
                if (o["processed"] != null) WorkProcessed.Text = Util.Fmt((double)o["processed"]);
                break;
            case "info":
                Log($"Video: {(double)o["duration"]:0} sn · {(int)o["width"]}×{(int)o["height"]} · {(double)o["fps"]:0.##} FPS · {(string)o["vcodec"]} · {(double)o["size_mb"]:0} MB · ses: {((bool)o["has_audio"] ? (string)o["acodec"] + ", " + (int)o["channels"] + " kanal" : "yok")}");
                break;
            case "log": Log((string)o["msg"]); break;
            case "clip":
                _clipsThisRun++; WorkClips.Text = _clipsThisRun.ToString();
                Log($"Klip hazır ({(int)(double)o["score"]}/100): {(string)o["title"]}");
                break;
            case "paused": WorkStage.Text += "  (duraklatıldı)"; break;
            case "error": Log("" + (string)o["message"]); break;
            case "cancelled": Log("İşlem güvenli şekilde iptal edildi."); break;
            case "done": Log("Tamamlandı."); WorkBar.Value = 100; WorkPct.Text = "%100"; WorkEta.Text = "—"; break;
            case "exported": Log("Dışa aktarıldı: " + (string)o["folder"]); break;
        }
    }

    void Log(string s)
    {
        LogList.Items.Add($"{DateTime.Now:HH:mm:ss}  {s}");
        if (LogList.Items.Count > 500) LogList.Items.RemoveAt(0);
        LogList.ScrollIntoView(LogList.Items[^1]);
    }

    void SetWorkButtons(bool running)
    {
        BtnPause.IsEnabled = running; BtnCancel.IsEnabled = running; BtnResume.IsEnabled = false;
    }

    void Pause_Click(object s, RoutedEventArgs e)
    {
        if (_currentCtrl == null) return;
        Directory.CreateDirectory(_currentCtrl);
        File.WriteAllText(Path.Combine(_currentCtrl, "pause.flag"), "1");
        BtnPause.IsEnabled = false; BtnResume.IsEnabled = true;
        Log("Duraklatma istendi.");
    }

    void Resume_Click(object s, RoutedEventArgs e)
    {
        if (_currentCtrl == null) return;
        try { File.Delete(Path.Combine(_currentCtrl, "pause.flag")); } catch { }
        BtnPause.IsEnabled = true; BtnResume.IsEnabled = false;
        Log("Devam ediliyor.");
    }

    void Cancel_Click(object s, RoutedEventArgs e)
    {
        if (_currentCtrl == null) return;
        if (MessageBox.Show("İşlem güvenli şekilde iptal edilsin mi? Tamamlanan aşamalar saklanır, sonra kaldığı yerden devam edebilirsin.", "SHORTS STÜDYOSU", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        File.WriteAllText(Path.Combine(_currentCtrl, "cancel.flag"), "1");
        try { File.Delete(Path.Combine(_currentCtrl, "pause.flag")); } catch { }
        foreach (var q in _queue.Where(q => q.Status == "Bekliyor").ToList()) q.Status = "İptal edildi";
        Log("İptal istendi…");
    }

    // ------------------------------------------------------------ projeler
    void LoadProjects()
    {
        _projects.Clear();
        if (!Directory.Exists(Paths.Projects)) return;
        foreach (var d in Directory.GetDirectories(Paths.Projects).OrderByDescending(x => x))
        {
            try { if (File.Exists(Path.Combine(d, "project.json"))) _projects.Add(ProjectInfo.Load(d)); } catch { }
        }
        StatProjects.Text = _projects.Count.ToString();
        StatClips.Text = _projects.Sum(p => p.ClipCount).ToString();
    }

    void ProjectList_DoubleClick(object s, MouseButtonEventArgs e) => OpenProject_Click(s, null);

    void OpenProject_Click(object s, RoutedEventArgs e)
    {
        if (ProjectList.SelectedItem is not ProjectInfo p) return;
        RefreshGalleryProjects(p.Dir);
        NavGallery.IsChecked = true;
    }

    void ResumeProject_Click(object s, RoutedEventArgs e)
    {
        if (ProjectList.SelectedItem is not ProjectInfo p) return;
        if (!File.Exists(p.Source)) { MessageBox.Show("Kaynak video bulunamadı:\n" + p.Source, "SHORTS STÜDYOSU"); return; }
        _queue.Add(new QueueItem { Source = p.Source, ProjectDir = p.Dir });
        RunQueue();
    }

    void DeleteProject_Click(object s, RoutedEventArgs e)
    {
        if (ProjectList.SelectedItem is not ProjectInfo p) return;
        if (_queue.Any(q => q.ProjectDir == p.Dir && q.Status.StartsWith("İşleniyor"))) { MessageBox.Show("Bu proje şu an işleniyor."); return; }
        if (MessageBox.Show($"'{p.Name}' projesi silinsin mi? (Kaynak videon ve dışa aktarılan dosyalar silinmez.)", "SHORTS STÜDYOSU", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        Player.Stop(); Player.Source = null;
        try { Directory.Delete(p.Dir, true); } catch (Exception ex) { MessageBox.Show("Silinemedi: " + ex.Message); }
        LoadProjects(); RefreshGalleryProjects();
    }

    // ------------------------------------------------------------ galeri
    void RefreshGalleryProjects(string select = null)
    {
        var cur = select ?? (GalleryProject.SelectedItem as ProjectInfo)?.Dir;
        var list = _projects.Where(p => p.ClipCount > 0).ToList();
        GalleryProject.ItemsSource = list;
        GalleryProject.SelectedItem = list.FirstOrDefault(p => p.Dir == cur) ?? list.FirstOrDefault();
        if (list.Count == 0) { _clips.Clear(); GalleryNote.Text = "Henüz üretilmiş klip yok."; }
    }

    void GalleryProject_Changed(object s, SelectionChangedEventArgs e) => LoadClips();

    void LoadClips()
    {
        _clips.Clear();
        try { Player.Stop(); Player.Source = null; } catch { }
        if (GalleryProject.SelectedItem is not ProjectInfo p) return;
        var clipsDir = Path.Combine(p.Dir, "clips");
        if (!Directory.Exists(clipsDir)) return;
        foreach (var d in Directory.GetDirectories(clipsDir))
        {
            try { if (File.Exists(Path.Combine(d, "clip.json"))) _clips.Add(ClipItem.Load(p.Dir, Path.GetFileName(d))); } catch { }
        }
        var sorted = _clips.OrderByDescending(c => c.Score).ToList();
        _clips.Clear(); foreach (var c in sorted) _clips.Add(c);
        GalleryNote.Text = $"{_clips.Count} klip";
        if (_clips.Count > 0) ClipList.SelectedIndex = 0;
    }

    ClipItem Sel => ClipList.SelectedItem as ClipItem;

    void ClipList_Changed(object s, SelectionChangedEventArgs e)
    {
        var c = Sel;
        if (c == null) return;
        DTitle.Text = c.Title;
        DScore.Text = $"Kalite puanı: {c.Score}/100 — tahmini kalite ve etkileşim potansiyeli (viral olma garantisi değildir). Süre: {c.Duration:0} sn · Kaynak: {c.Range}";
        DBreak.Text = c.Breakdown; DIssues.Text = c.Issues;
        DAlts.Text = string.IsNullOrEmpty(c.AltTitles) ? "—" : c.AltTitles;
        DDesc.Text = c.Description;
        LoadPlayer(c, autoplay: false);
    }

    void LoadPlayer(ClipItem c, bool autoplay)
    {
        if (c?.Preview == null || !File.Exists(c.Preview)) { PlayerHint.Text = "Önizleme bulunamadı"; PlayerHint.Visibility = Visibility.Visible; Player.Source = null; return; }
        PlayerHint.Visibility = Visibility.Collapsed;
        Player.Source = new Uri(c.Preview);
        if (autoplay) Player.Play(); else { Player.Play(); Player.Pause(); }
    }

    void Play_Click(object s, RoutedEventArgs e) { if (Player.Source == null && Sel != null) LoadPlayer(Sel, true); else Player.Play(); }
    void Stop_Click(object s, RoutedEventArgs e) => Player.Pause();
    void Player_Ended(object s, RoutedEventArgs e) { Player.Position = TimeSpan.Zero; Player.Pause(); }

    void Full_Click(object s, RoutedEventArgs e)
    {
        if (Sel?.Preview == null) return;
        Player.Pause();
        new PlayerWindow(new[] { Sel }) { Owner = this }.Show();
    }

    void Compare_Click(object s, RoutedEventArgs e)
    {
        var sel = ClipList.SelectedItems.Cast<ClipItem>().Take(3).ToArray();
        if (sel.Length < 2) { MessageBox.Show("Karşılaştırmak için Ctrl tuşuyla en az 2 klip seç.", "SHORTS STÜDYOSU"); return; }
        Player.Pause();
        new PlayerWindow(sel) { Owner = this }.Show();
    }

    void CopyText_Click(object s, RoutedEventArgs e)
    {
        if (Sel == null) return;
        try { Clipboard.SetText(Sel.Title + "\n\n" + Sel.Description); } catch { }
    }

    async void ApplyStyle_Click(object s, RoutedEventArgs e)
    {
        var c = Sel;
        if (c == null || StylePick.SelectedItem is not Opt st) return;
        if (_current != null) { MessageBox.Show("Önce devam eden işlemin bitmesini bekle.", "SHORTS STÜDYOSU"); return; }
        Player.Stop(); Player.Source = null;  // dosya kilidini bırak
        NavWork.IsChecked = true;
        var (code, evs) = await RunTracked($"rerender {EngineRun.Q(c.ProjectDir)} --clip {c.Id} --style {st.Id}", Path.Combine(c.ProjectDir, "ctrl"), "Stil uygulanıyor: " + c.Title);
        NavGallery.IsChecked = true;
        LoadClips();
        if (code != 0) MessageBox.Show("Yeniden üretilemedi: " + ErrorOf(evs), "SHORTS STÜDYOSU");
    }

    void ExportSel_Click(object s, RoutedEventArgs e) => Export(ClipList.SelectedItems.Cast<ClipItem>().ToList());
    void ExportAll_Click(object s, RoutedEventArgs e) => Export(_clips.ToList());

    string OutRoot => string.IsNullOrWhiteSpace((string)_settings["output_dir"]) ? Paths.DefaultOutput : (string)_settings["output_dir"];

    async void Export(List<ClipItem> clips)
    {
        if (clips.Count == 0) { MessageBox.Show("Dışa aktarılacak klip seç.", "SHORTS STÜDYOSU"); return; }
        if (_current != null) { MessageBox.Show("Önce devam eden işlemin bitmesini bekle.", "SHORTS STÜDYOSU"); return; }
        var plats = new List<string>();
        if (ExpYt.IsChecked == true) plats.Add("youtube");
        if (ExpTt.IsChecked == true) plats.Add("tiktok");
        if (ExpIg.IsChecked == true) plats.Add("instagram");
        if (plats.Count == 0) { MessageBox.Show("En az bir platform seç.", "SHORTS STÜDYOSU"); return; }
        Player.Pause();
        var pdir = clips[0].ProjectDir;
        Directory.CreateDirectory(OutRoot);
        NavWork.IsChecked = true;
        var (code, evs) = await RunTracked($"export {EngineRun.Q(pdir)} --clips {string.Join(",", clips.Select(c => c.Id))} --platforms {string.Join(",", plats)} --out {EngineRun.Q(OutRoot)}",
            Path.Combine(pdir, "ctrl"), $"Dışa aktarılıyor ({clips.Count} klip × {plats.Count} platform)");
        var done = evs.LastOrDefault(x => (string)x["ev"] == "done");
        if (code == 0 && done != null)
        {
            if (MessageBox.Show($"{(int)done["exported"]} video dışa aktarıldı.\n\nKlasör açılsın mı?", "SHORTS STÜDYOSU", MessageBoxButton.YesNo, MessageBoxImage.Information) == MessageBoxResult.Yes)
                Util.OpenFolder((string)done["folder"]);
        }
        else if (code != 2) MessageBox.Show("Dışa aktarma tamamlanamadı: " + ErrorOf(evs), "SHORTS STÜDYOSU");
    }

    void OpenOut_Click(object s, RoutedEventArgs e) { Directory.CreateDirectory(OutRoot); Util.OpenFolder(OutRoot); }

    // ------------------------------------------------------------ modeller
    readonly Dictionary<string, EngineRun> _downloads = new();

    void ModelDownload_Click(object s, RoutedEventArgs e)
    {
        var m = _models.FirstOrDefault(x => x.Id == (string)((Button)s).Tag);
        if (m == null) return;
        if (m.Installed) { MessageBox.Show("Bu model zaten yüklü.", "SHORTS STÜDYOSU"); return; }
        StartDownload(m);
    }

    void StartDownload(ModelItem m)
    {
        if (_downloads.ContainsKey(m.Id)) return;
        var r = new EngineRun();
        var ctrl = Path.Combine(Paths.Data, "ctrl_dl_" + m.Id);
        string err = null;
        r.Event += o => Dispatcher.BeginInvoke(() =>
        {
            var ev = (string)o["ev"];
            if (ev == "progress") m.Progress = (double)o["pct"];
            else if (ev == "error") err = (string)o["message"];
        });
        r.Exited += code => Dispatcher.BeginInvoke(async () =>
        {
            _downloads.Remove(m.Id);
            m.Busy = false;
            if (code == 0) { m.Installed = true; m.Progress = 100; await RefreshSysInfo(); }
            else MessageBox.Show($"{m.Title} indirilemedi.\n{err ?? "İnternet bağlantını kontrol et. Tekrar denediğinde kaldığı yerden devam eder."}", "SHORTS STÜDYOSU");
        });
        m.Busy = true;
        _downloads[m.Id] = r;
        try { r.Start($"download {m.Id} --ctrl {EngineRun.Q(ctrl)}"); }
        catch (Exception ex) { _downloads.Remove(m.Id); m.Busy = false; MessageBox.Show(ex.Message); }
    }

    async void ModelDelete_Click(object s, RoutedEventArgs e)
    {
        var m = _models.FirstOrDefault(x => x.Id == (string)((Button)s).Tag);
        if (m == null || !m.Installed) return;
        if (_current != null) { MessageBox.Show("İşlem sürerken model silinemez."); return; }
        if (MessageBox.Show($"{m.Title} silinsin mi? ({m.SizeText} yer açılır)", "SHORTS STÜDYOSU", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        await EngineRun.RunOnce($"delete {m.Id}");
        await RefreshSysInfo();
    }

    // ------------------------------------------------------------ ayarlar
    void LoadSettingsUi()
    {
        _settings = Util.LoadSettings();
        var w = new[] { new Opt("whisper-small", "Whisper Small — hızlı (önerilen, CPU)"), new Opt("whisper-medium", "Whisper Medium — daha doğru"), new Opt("whisper-turbo", "Whisper Large-v3 Turbo — en doğru (GPU önerilir)") };
        var l = new[] { new Opt("auto", "Otomatik algıla"), new Opt("tr", "Türkçe"), new Opt("en", "İngilizce"), new Opt("de", "Almanca"), new Opt("es", "İspanyolca"), new Opt("fr", "Fransızca"), new Opt("ar", "Arapça"), new Opt("ru", "Rusça") };
        var d = new[] { new Opt("auto", "Otomatik (GPU varsa GPU, yoksa CPU)"), new Opt("cpu", "Yalnızca CPU"), new Opt("cuda", "GPU (NVIDIA)") };
        var m = new[] { new Opt("auto", "Otomatik (yüklü model varsa kullan)"), new Opt("llm-1.5b", "Qwen2.5 1.5B (hafif)"), new Opt("llm-3b", "Qwen2.5 3B (gelişmiş)"), new Opt("off", "Kapalı (kural tabanlı)") };
        SWhisper.ItemsSource = w; SLang.ItemsSource = l; SDevice.ItemsSource = d; SLlm.ItemsSource = m; SStyle.ItemsSource = Styles;
        Pick(SWhisper, w, Str("whisper", "whisper-small")); Pick(SLang, l, Str("language", "auto")); Pick(SDevice, d, Str("device", "auto"));
        Pick(SLlm, m, Str("llm", "auto")); Pick(SStyle, Styles, Str("style", "auto"));
        SMin.Text = Str("min_len", "15"); SMax.Text = Str("max_len", "60"); SScore.Text = Str("min_score", "50"); SMaxClips.Text = Str("max_clips", "");
        SAtLeast.IsChecked = Bool("at_least_one", true); SSubs.IsChecked = Bool("subtitles", true); SEmoji.IsChecked = Bool("emoji", true);
        STitle.IsChecked = Bool("title_band", true); SHook.IsChecked = Bool("hook", true); STrim.IsChecked = Bool("trim_silence", true);
        SEffects.IsChecked = Bool("effects", true); SAudio.IsChecked = Bool("audio_enhance", true); SHiRes.IsChecked = Bool("hi_res", false);
        SBroll.IsChecked = Bool("broll", false); SPexels.Text = Str("pexels_key", ""); SOut.Text = Str("output_dir", Paths.DefaultOutput);
        if (_settings["output_dir"] == null) _settings["output_dir"] = Paths.DefaultOutput;
    }

    string Str(string k, string def) => _settings[k] is JsonValue v ? v.ToString() : def;
    bool Bool(string k, bool def) => _settings[k] is JsonValue v && v.TryGetValue<bool>(out var b) ? b : def;
    static void Pick(ComboBox c, Opt[] opts, string id) => c.SelectedItem = opts.FirstOrDefault(o => o.Id == id) ?? opts[0];

    void SaveSettings_Click(object s, RoutedEventArgs e)
    {
        double.TryParse(SMin.Text, out var mn); double.TryParse(SMax.Text, out var mx); double.TryParse(SScore.Text, out var sc);
        if (mn < 5) mn = 15; if (mx < mn + 5) mx = Math.Max(60, mn + 5); if (sc <= 0 || sc > 100) sc = 50;
        _settings["whisper"] = ((Opt)SWhisper.SelectedItem).Id; _settings["language"] = ((Opt)SLang.SelectedItem).Id;
        _settings["device"] = ((Opt)SDevice.SelectedItem).Id; _settings["llm"] = ((Opt)SLlm.SelectedItem).Id; _settings["style"] = ((Opt)SStyle.SelectedItem).Id;
        _settings["min_len"] = mn; _settings["max_len"] = mx; _settings["min_score"] = sc;
        _settings["max_clips"] = int.TryParse(SMaxClips.Text, out var mc) && mc > 0 ? mc : null;
        _settings["at_least_one"] = SAtLeast.IsChecked == true; _settings["subtitles"] = SSubs.IsChecked == true; _settings["emoji"] = SEmoji.IsChecked == true;
        _settings["title_band"] = STitle.IsChecked == true; _settings["hook"] = SHook.IsChecked == true; _settings["trim_silence"] = STrim.IsChecked == true;
        _settings["effects"] = SEffects.IsChecked == true; _settings["audio_enhance"] = SAudio.IsChecked == true; _settings["hi_res"] = SHiRes.IsChecked == true;
        _settings["broll"] = SBroll.IsChecked == true; _settings["pexels_key"] = SPexels.Text.Trim(); _settings["output_dir"] = SOut.Text.Trim();
        if (SBroll.IsChecked == true && string.IsNullOrWhiteSpace(SPexels.Text)) MessageBox.Show("B-roll için ücretsiz Pexels API anahtarı gerekir; anahtar yoksa B-roll atlanır.", "SHORTS STÜDYOSU");
        Util.SaveSettings(_settings);
        MessageBox.Show("Ayarlar kaydedildi. Yeni eklenen videolarda geçerli olur.", "SHORTS STÜDYOSU");
    }

    void BrowseOut_Click(object s, RoutedEventArgs e)
    {
        var d = new OpenFolderDialog { Title = "Çıktı klasörü" };
        if (d.ShowDialog(this) == true) SOut.Text = d.FolderName;
    }

    void OpenLogs_Click(object s, RoutedEventArgs e) { Directory.CreateDirectory(Paths.Logs); Util.OpenFolder(Paths.Logs); }
}
