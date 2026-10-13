using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using China1.Core;

namespace China1.Desktop;

internal sealed class EnemyOverlayWindow : Window
{
    private readonly StackPanel rows = new();
    private OverlaySettings settings = new();

    public EnemyOverlayWindow()
    {
        Title = "China#1 Enemy Info";
        Width = 330; Height = 260;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = new SolidColorBrush(Color.FromArgb(230, 9, 12, 22));
        Topmost = true;
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.NoResize;
        Content = new Border
        {
            CornerRadius = new CornerRadius(12),
            BorderBrush = new SolidColorBrush(Color.FromArgb(80, 139, 124, 255)),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(14),
            Child = rows
        };
        rows.Children.Add(Label("ENEMY INFO", 12, Color.FromRgb(154, 143, 255)));
        rows.Children.Add(Label("Waiting for a supported world session", 13, Color.FromRgb(159, 167, 190)));
        SourceInitialized += (_, _) => ApplyClickThrough();
    }

    public void Configure(OverlaySettings next)
    {
        settings = next;
        Opacity = settings.Opacity;
        Left = settings.X; Top = settings.Y;
        ApplyClickThrough();
        if (settings.Enabled && !IsVisible) Show();
        if (!settings.Enabled && IsVisible) Hide();
    }

    public void Update(GameSnapshot snapshot, China1Settings appSettings)
    {
        if (!Dispatcher.CheckAccess()) { Dispatcher.Invoke(() => Update(snapshot, appSettings)); return; }
        rows.Children.Clear();
        rows.Children.Add(Label("ENEMY INFO", 12, Color.FromRgb(154, 143, 255)));
        var players = snapshot.NearbyPlayers.Value ?? [];
        var ordered = appSettings.EnemySort == "dps" ? players.OrderByDescending(value => value.ObservedDps) : players.OrderBy(value => value.DistanceTiles ?? double.MaxValue);
        int limit = appSettings.NearbyLimit < 0 ? int.MaxValue : appSettings.NearbyLimit;
        foreach (var player in ordered.Take(limit))
        {
            string name = appSettings.PlayerNames ? player.ReceivedName ?? "Name unavailable" : "Nearby player";
            string detail = $"{(player.DistanceTiles.HasValue ? player.DistanceTiles.Value.ToString("0.0") + " tiles" : "distance —")}  ·  {(player.ObservedDps > 0 ? player.ObservedDps.ToString("N0") + " observed DPS" : "DPS —")}";
            rows.Children.Add(Label(name, 14, Colors.White, new Thickness(0, 10, 0, 0)));
            rows.Children.Add(Label(detail, 11, Color.FromRgb(150, 157, 181)));
        }
        if (!players.Any()) rows.Children.Add(Label(snapshot.NearbyPlayers.Detail ?? "No nearby players received", 12, Color.FromRgb(150, 157, 181), new Thickness(0, 12, 0, 0)));
    }

    private static TextBlock Label(string text, double size, System.Windows.Media.Color color, Thickness? margin = null) => new()
    {
        Text = text, FontFamily = new FontFamily("Segoe UI Variable"), FontSize = size,
        Foreground = new SolidColorBrush(color), Margin = margin ?? new Thickness(0), TextTrimming = TextTrimming.CharacterEllipsis
    };

    private void ApplyClickThrough()
    {
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero) return;
        int style = GetWindowLong(handle, -20);
        style = settings.ClickThrough ? style | 0x20 : style & ~0x20;
        SetWindowLong(handle, -20, style | 0x80);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr window, int index);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr window, int index, int value);
}
