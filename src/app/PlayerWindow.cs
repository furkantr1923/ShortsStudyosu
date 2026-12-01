using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace ShortsStudyosu;

/// <summary>Tam ekran oynatma (tek klip) veya yan yana karşılaştırma (2-3 klip).</summary>
public class PlayerWindow : Window
{
    readonly List<MediaElement> _players = new();

    public PlayerWindow(ClipItem[] clips)
    {
        Title = clips.Length == 1 ? clips[0].Title : "Klip karşılaştırma";
        Background = Brushes.Black;
        WindowState = WindowState.Maximized;
        var grid = new Grid();
        var row = new Grid();
        for (int i = 0; i < clips.Length; i++)
        {
            row.ColumnDefinitions.Add(new ColumnDefinition());
            var c = clips[i];
            var panel = new DockPanel { Margin = new Thickness(10) };
            var cap = new TextBlock
            {
                Text = clips.Length > 1 ? $"{c.ScoreText}  ·  {c.Title}" : c.Title, Foreground = Brushes.White, FontSize = 15,
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8), HorizontalAlignment = HorizontalAlignment.Center
            };
            DockPanel.SetDock(cap, Dock.Top);
            panel.Children.Add(cap);
            var me = new MediaElement { LoadedBehavior = MediaState.Manual, Stretch = Stretch.Uniform, Source = new Uri(c.Preview) };
            me.MediaEnded += (_, _) => { me.Position = TimeSpan.Zero; me.Play(); };
            panel.Children.Add(me);
            Grid.SetColumn(panel, i);
            row.Children.Add(panel);
            _players.Add(me);
        }
        grid.Children.Add(row);
        grid.Children.Add(new TextBlock
        {
            Text = "Boşluk: oynat/durdur · Esc: kapat", Foreground = Brushes.Gray, Margin = new Thickness(12),
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom
        });
        Content = grid;
        bool playing = true;
        Loaded += (_, _) => _players.ForEach(p => p.Play());
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) Close();
            if (e.Key == Key.Space) { playing = !playing; _players.ForEach(p => { if (playing) p.Play(); else p.Pause(); }); }
        };
        Closed += (_, _) => _players.ForEach(p => { p.Stop(); p.Source = null; });
    }
}
