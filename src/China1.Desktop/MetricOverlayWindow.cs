using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Input;
using System.Windows.Media;
using China1.Core;

namespace China1.Desktop;

internal sealed class MetricOverlayWindow : Window
{
    private readonly TextBlock title;
    private readonly TextBlock primary;
    private readonly TextBlock secondary;
    private readonly TextBlock detail;
    private IntPtr handle;
    private bool closing;
    private OverlaySettings settings = new();
    public event Action<double, double>? Moved;

    public MetricOverlayWindow(string label)
    {
        Title = $"China#1 {label} overlay"; Width = 306; Height = 142;
        WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; AllowsTransparency = true;
        Background = Brushes.Transparent; Topmost = true; ShowInTaskbar = false; ShowActivated = false;
        var panel = new StackPanel();
        title = new() { Text = $"CHINA#1 · {label.ToUpperInvariant()}", FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Color.FromRgb(166, 157, 255)) };
        primary = new() { Text = "—", FontSize = 26, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, Margin = new Thickness(0, 6, 0, 0) };
        secondary = new() { Text = "Waiting for a live session", FontSize = 11, Foreground = new SolidColorBrush(Color.FromRgb(184, 190, 211)) };
        detail = new() { Text = "Sampling gaps are excluded", FontSize = 10, Foreground = new SolidColorBrush(Color.FromRgb(125, 134, 161)), Margin = new Thickness(0, 7, 0, 0), TextWrapping = TextWrapping.Wrap };
        panel.Children.Add(title); panel.Children.Add(primary); panel.Children.Add(secondary); panel.Children.Add(detail);
        var frame = new Border { Background = new SolidColorBrush(Color.FromArgb(246, 13, 17, 29)), BorderBrush = new SolidColorBrush(Color.FromRgb(69, 62, 120)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(13), Padding = new Thickness(16, 13, 16, 12), Child = panel };
        frame.MouseLeftButtonDown += (_, _) => { if (!settings.ClickThrough) { DragMove(); Moved?.Invoke(Left, Top); } };
        Content = frame;
        SourceInitialized += (_, _) => { handle = new WindowInteropHelper(this).Handle; };
        Closing += (_, args) => { if (!closing) { args.Cancel = true; Hide(); } };
    }

    public void Configure(OverlaySettings settings)
    {
        this.settings = settings;
        Opacity = Math.Clamp(settings.Opacity, .25, 1); Left = settings.X; Top = settings.Y;
        if (settings.Enabled) { if (!IsVisible) Show(); } else Hide();
        if (handle == IntPtr.Zero) return;
        long style = GetWindowLongPtr(handle, -20).ToInt64() | 0x08000080;
        if (settings.ClickThrough) style |= 0x20; else style &= ~0x20L;
        SetWindowLongPtr(handle, -20, new IntPtr(style));
    }

    public void UpdateXp(XpSessionMetrics value)
    {
        primary.Text = value.RecentPerHour is double rate ? $"{rate:N0} XP/h" : "Measuring…";
        secondary.Text = $"{value.Character} · level {value.Level} · net {value.Net:N0}";
        detail.Text = value.SecondsToNext is double eta ? $"Next level in {TimeSpan.FromSeconds(eta):hh\\:mm\\:ss}" : value.Status;
    }

    public void UpdateDps(DpsSessionMetrics value)
    {
        primary.Text = value.RecentDps is double rate ? $"{rate:N0} DPS" : "Measuring…";
        secondary.Text = $"{value.TotalDamage:N0} damage · {value.Hits:N0} hits";
        detail.Text = value.SessionDps is double average ? $"Session {average:N0} DPS · fresh visuals only" : value.Status;
    }

    public void DisposeOverlay() { closing = true; Close(); }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr window, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern IntPtr SetWindowLongPtr(IntPtr window, int index, IntPtr value);
}
