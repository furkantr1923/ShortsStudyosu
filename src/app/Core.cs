using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ShortsStudyosu;

public static class Paths
{
    public static string AppDir => AppContext.BaseDirectory;
    public static string Data => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ShortsStudyosu");
    public static string Projects => Path.Combine(Data, "projects");
    public static string Logs => Path.Combine(Data, "logs");
    public static string Downloads => Path.Combine(Data, "downloads");
    public static string SettingsFile => Path.Combine(Data, "settings.json");
    public static string Python => Path.Combine(AppDir, "runtime", "python", "python.exe");
    public static string EngineMain => Path.Combine(AppDir, "engine", "main.py");
    public static string DefaultOutput => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "SHORTS_STUDYOSU_OUTPUT");
}

/// <summary>Python motorunu alt süreç olarak çalıştırır; stdout'taki JSON olaylarını iletir.</summary>
public class EngineRun
{
    public Process Proc;
    public event Action<JsonObject> Event;
    public event Action<int> Exited;
    public readonly StringBuilder Stderr = new();

    public static string Q(string s) => "\"" + s.Replace("\"", "\\\"") + "\"";

    public void Start(string args)
    {
        if (!File.Exists(Paths.Python))
            throw new FileNotFoundException("Gömülü Python bulunamadı. Uygulamayı yeniden kurun.", Paths.Python);
        var psi = new ProcessStartInfo(Paths.Python, "-u -X utf8 " + Q(Paths.EngineMain) + " " + args)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
            WorkingDirectory = Path.Combine(Paths.AppDir, "engine"),
        };
        psi.Environment["PYTHONIOENCODING"] = "utf-8";
        psi.Environment["PYTHONNOUSERSITE"] = "1";
        psi.Environment["SS_DATA"] = Paths.Data;
        Proc = new Process { StartInfo = psi, EnableRaisingEvents = true };
        Proc.OutputDataReceived += (_, e) =>
        {
            if (string.IsNullOrWhiteSpace(e.Data) || !e.Data.TrimStart().StartsWith("{")) return;
            try { if (JsonNode.Parse(e.Data) is JsonObject o) Event?.Invoke(o); } catch { }
        };
        Proc.ErrorDataReceived += (_, e) => { if (e.Data != null && Stderr.Length < 20000) Stderr.AppendLine(e.Data); };
        Proc.Exited += (_, _) => { try { Proc.WaitForExit(); } catch { } Exited?.Invoke(Proc.ExitCode); };
        Proc.Start();
        try { Proc.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }  // bilgisayar akıcı kalsın
        Proc.BeginOutputReadLine();
        Proc.BeginErrorReadLine();
    }

    public void Kill() { try { if (Proc != null && !Proc.HasExited) Proc.Kill(true); } catch { } }

    /// <summary>Kısa komutlar için: tüm olayları toplayıp döndürür.</summary>
    public static Task<List<JsonObject>> RunOnce(string args)
    {
        var tcs = new TaskCompletionSource<List<JsonObject>>();
        var list = new List<JsonObject>();
        var r = new EngineRun();
        r.Event += o => { lock (list) list.Add(o); };
        r.Exited += _ => tcs.TrySetResult(list);
        try { r.Start(args); } catch (Exception ex) { tcs.TrySetException(ex); }
        return tcs.Task;
    }
}

public abstract class Bindable : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler PropertyChanged;
    protected void Set<T>(ref T f, T v, [CallerMemberName] string n = null)
    {
        if (Equals(f, v)) return;
        f = v; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
    }
    protected void Raise(string n) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
}

public class QueueItem : Bindable
{
    public string Source { get; set; }      // dosya yolu veya URL
    public bool IsUrl { get; set; }
    public string ProjectDir { get; set; }
    string _status = "Bekliyor"; public string Status { get => _status; set => Set(ref _status, value); }
    public string Name => IsUrl ? Source : Path.GetFileName(Source);
}

public class ProjectInfo : Bindable
{
    public string Dir { get; set; }
    public string Name { get; set; }
    public string Source { get; set; }
    public string Status { get; set; }
    public int ClipCount { get; set; }
    public string Created { get; set; }
    public string StatusText => Status switch
    {
        "done" => ClipCount > 0 ? $"Tamamlandı · {ClipCount} klip" : "Tamamlandı · klip yok",
        "analyzing" => "Yarıda kaldı (devam ettirilebilir)",
        "cancelled" => "İptal edildi (devam ettirilebilir)",
        "error" => "Hata",
        _ => "Yeni"
    };
    public override string ToString() => Name;

    public static ProjectInfo Load(string dir)
    {
        var o = JsonNode.Parse(File.ReadAllText(Path.Combine(dir, "project.json"))) as JsonObject;
        return new ProjectInfo
        {
            Dir = dir, Name = (string)o["name"] ?? Path.GetFileName(dir), Source = (string)o["source"],
            Status = (string)o["status"] ?? "new", ClipCount = (o["clips"] as JsonArray)?.Count ?? 0,
            Created = (string)o["created"] ?? Directory.GetCreationTime(dir).ToString("yyyy-MM-dd HH:mm"),
        };
    }
}

public class ClipItem : Bindable
{
    public string Id { get; set; }
    public string ProjectDir { get; set; }
    public string Title { get; set; }
    public int Score { get; set; }
    public double Duration { get; set; }
    public string Preview { get; set; }
    public string Cover { get; set; }
    public string Hashtags { get; set; }
    public string Description { get; set; }
    public string AltTitles { get; set; }
    public string Summary { get; set; }
    public string Breakdown { get; set; }
    public string Issues { get; set; }
    public string Range { get; set; }
    public System.Windows.Media.ImageSource CoverImage { get; set; }
    public string ScoreText => $"{Score}/100";
    public string Info => $"{Duration:0} sn · {Range}";

    public static ClipItem Load(string projectDir, string id)
    {
        var p = Path.Combine(projectDir, "clips", id, "clip.json");
        var o = JsonNode.Parse(File.ReadAllText(p)) as JsonObject;
        var meta = o["meta"] as JsonObject;
        var yt = meta?["platforms"]?["youtube"] as JsonObject;
        var c = new ClipItem
        {
            Id = id, ProjectDir = projectDir, Title = (string)meta?["title"] ?? id, Score = (int)(double)o["score"],
            Duration = (double?)o["out_dur"] ?? 0, Preview = (string)o["preview"], Cover = (string)o["cover"],
            Hashtags = string.Join(" ", (yt?["hashtags"] as JsonArray)?.Select(x => (string)x) ?? Array.Empty<string>()),
            Description = (string)yt?["description"] ?? "", Summary = (string)meta?["summary"] ?? "",
            AltTitles = string.Join("\n", (meta?["alt_titles"] as JsonArray)?.Select(x => "• " + (string)x) ?? Array.Empty<string>()),
        };
        var parts = o["parts"] as JsonObject;
        if (parts != null) c.Breakdown = string.Join("\n", parts.Select(kv => $"{kv.Key}: {kv.Value}"));
        var iss = o["issues"] as JsonArray;
        c.Issues = iss != null && iss.Count > 0 ? "Not: " + string.Join(", ", iss.Select(x => (string)x)) : "";
        double s = (double?)o["start"] ?? 0, e = (double?)o["end"] ?? 0;
        c.Range = $"{TimeSpan.FromSeconds(s):hh\\:mm\\:ss} – {TimeSpan.FromSeconds(e):hh\\:mm\\:ss}";
        if (c.Cover != null && File.Exists(c.Cover)) c.CoverImage = Util.LoadImage(c.Cover, 120);
        return c;
    }
}

public class ModelItem : Bindable
{
    public string Id { get; set; }
    public string Title { get; set; }
    public string Desc { get; set; }
    public int SizeMb { get; set; }
    bool _inst; public bool Installed { get => _inst; set { Set(ref _inst, value); Raise(nameof(StateText)); } }
    double _prog; public double Progress { get => _prog; set => Set(ref _prog, value); }
    bool _busy; public bool Busy { get => _busy; set { Set(ref _busy, value); Raise(nameof(StateText)); } }
    public string SizeText => SizeMb >= 1000 ? $"{SizeMb / 1024.0:0.0} GB" : $"{SizeMb} MB";
    public string StateText => Busy ? "İndiriliyor…" : Installed ? "Yüklü" : "Yüklü değil";
}

public static class Util
{
    public static System.Windows.Media.Imaging.BitmapImage LoadImage(string path, int decodeWidth = 0)
    {
        try
        {
            var bi = new System.Windows.Media.Imaging.BitmapImage();
            bi.BeginInit();
            bi.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;  // dosyayı kilitleme
            bi.CreateOptions = System.Windows.Media.Imaging.BitmapCreateOptions.IgnoreImageCache;
            bi.UriSource = new Uri(path);
            if (decodeWidth > 0) bi.DecodePixelWidth = decodeWidth;
            bi.EndInit();
            bi.Freeze();
            return bi;
        }
        catch { return null; }
    }

    public static JsonObject LoadSettings()
    {
        try { if (File.Exists(Paths.SettingsFile)) return JsonNode.Parse(File.ReadAllText(Paths.SettingsFile)) as JsonObject ?? new(); }
        catch { }
        return new JsonObject();
    }

    public static void SaveSettings(JsonObject o)
    {
        Directory.CreateDirectory(Paths.Data);
        File.WriteAllText(Paths.SettingsFile, o.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8);
    }

    public static string Fmt(double sec)
    {
        if (sec < 0) return "—";
        var t = TimeSpan.FromSeconds(sec);
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours} sa {t.Minutes} dk" : t.TotalMinutes >= 1 ? $"{t.Minutes} dk {t.Seconds} sn" : $"{t.Seconds} sn";
    }

    public static void OpenFolder(string p)
    {
        try { Process.Start(new ProcessStartInfo("explorer.exe", "\"" + p + "\"") { UseShellExecute = true }); } catch { }
    }
}

/// <summary>CPU / RAM (Windows API) ve GPU / VRAM (nvidia-smi) izleme.</summary>
public class SysMon
{
    [StructLayout(LayoutKind.Sequential)] struct FILETIME { public uint Low, High; public ulong V => ((ulong)High << 32) | Low; }
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out FILETIME idle, out FILETIME kernel, out FILETIME user);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    class MEMSTAT { public uint dwLength = (uint)Marshal.SizeOf(typeof(MEMSTAT)); public uint dwMemoryLoad; public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual; }
    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)] static extern bool GlobalMemoryStatusEx([In, Out] MEMSTAT m);

    ulong _pi, _pk, _pu;
    public double Cpu, RamUsedGb, RamTotalGb, Gpu = -1, VramUsed, VramTotal;
    public string GpuName;
    DateTime _lastGpu = DateTime.MinValue;
    bool _noSmi;

    public void Sample()
    {
        try
        {
            GetSystemTimes(out var i, out var k, out var u);
            ulong di = i.V - _pi, dk = k.V - _pk, du = u.V - _pu;
            if (_pi != 0 && dk + du > 0) Cpu = 100.0 * (dk + du - di) / (dk + du);
            _pi = i.V; _pk = k.V; _pu = u.V;
            var m = new MEMSTAT();
            if (GlobalMemoryStatusEx(m)) { RamTotalGb = m.ullTotalPhys / 1073741824.0; RamUsedGb = (m.ullTotalPhys - m.ullAvailPhys) / 1073741824.0; }
        }
        catch { }
        if (!_noSmi && (DateTime.Now - _lastGpu).TotalSeconds > 2.5)
        {
            _lastGpu = DateTime.Now;
            try
            {
                var psi = new ProcessStartInfo("nvidia-smi", "--query-gpu=utilization.gpu,memory.used,memory.total,name --format=csv,noheader,nounits")
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
                using var p = Process.Start(psi);
                var line = p.StandardOutput.ReadLine();
                p.WaitForExit(3000);
                var a = line?.Split(',');
                if (a != null && a.Length >= 4) { Gpu = double.Parse(a[0]); VramUsed = double.Parse(a[1]); VramTotal = double.Parse(a[2]); GpuName = a[3].Trim(); }
            }
            catch { _noSmi = true; Gpu = -1; }
        }
    }
}
