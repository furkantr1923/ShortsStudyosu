using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace ShortsStudyosu;

public partial class App : Application
{
    void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(Paths.Logs);
            File.AppendAllText(Path.Combine(Paths.Logs, "ui_errors.log"), $"{DateTime.Now:s} {e.Exception}\n\n");
        }
        catch { }
        MessageBox.Show("Beklenmeyen bir arayüz hatası oluştu. Ayrıntılar kayıt dosyasına yazıldı.\n\n" + e.Exception.Message,
            "SHORTS STÜDYOSU", MessageBoxButton.OK, MessageBoxImage.Warning);
        e.Handled = true;
    }
}
