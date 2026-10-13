using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;
using China1.Core;
using China1.Integration.Windows;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace China1.Desktop;

public sealed class MainWindow : Window
{
    private static readonly JsonSerializerOptions Json = CreateJson();
    private readonly WebView2 web = new();
    private readonly SettingsStore store = new();
    private readonly BlessObserver observer = new();
    private readonly EnemyOverlayWindow enemyOverlay = new();
    private readonly CharacterPreviewWindow characterPreview = new();
    private readonly NotificationLedger notificationLedger = new();
    private readonly HashSet<string> deliveredNotifications;
    private readonly EventSchedule eventSchedule;
    private readonly DispatcherTimer reminderTimer;
    private readonly TextBlock connection = new() { Text = "OFFLINE", FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Color.FromRgb(147, 153, 177)), VerticalAlignment = VerticalAlignment.Center };
    private China1Settings settings;
    private CancellationTokenSource? observationCancellation;
    private Task? observationTask;
    private bool ready;

    private static JsonSerializerOptions CreateJson()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        return options;
    }

    public MainWindow()
    {
        settings = store.Load();
        deliveredNotifications = notificationLedger.Load();
        string eventPath = Path.Combine(AppContext.BaseDirectory, "Web", "data", "event-catalogue.json");
        eventSchedule = File.Exists(eventPath) ? EventSchedule.Load(eventPath) : new EventSchedule([]);
        reminderTimer = new DispatcherTimer(TimeSpan.FromSeconds(15), DispatcherPriority.Background, (_, _) => CheckReminders(), Dispatcher);
        Title = "China#1"; Width = 1220; Height = 790; MinWidth = 820; MinHeight = 570;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.CanResize;
        Background = new SolidColorBrush(Color.FromRgb(6, 8, 15));
        WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = 38, ResizeBorderThickness = new Thickness(7), CornerRadius = new CornerRadius(0), GlassFrameThickness = new Thickness(0), UseAeroCaptionButtons = false });
        BuildFrame();
        observer.Snapshot += ObserverSnapshot;
        observer.Status += ObserverStatus;
        Loaded += async (_, _) => { reminderTimer.Start(); await InitializeAsync(); };
        Closed += async (_, _) =>
        {
            reminderTimer.Stop();
            observationCancellation?.Cancel();
            if (observationTask is not null) try { await observationTask; } catch (OperationCanceledException) { }
            await observer.DisposeAsync();
            enemyOverlay.Close(); characterPreview.Close(); web.Dispose();
        };
    }

    private void CheckReminders()
    {
        if (!settings.EffectiveNotifications.Enabled) return;
        var due = eventSchedule.Due(DateTimeOffset.UtcNow, settings.EffectiveNotifications.LeadMinutes, deliveredNotifications, TimeSpan.FromSeconds(30));
        foreach (var reminder in due)
        {
            deliveredNotifications.Add(reminder.Key);
            string local = TimeZoneInfo.ConvertTime(reminder.StartsAt, RigaTimeZone()).ToString("HH:mm");
            ShowNotification(reminder.Name, $"{reminder.Marker} at {local} · {settings.EffectiveNotifications.LeadMinutes} min warning");
        }
        if (due.Count > 0) notificationLedger.Save(deliveredNotifications);
    }

    private static TimeZoneInfo RigaTimeZone()
    {
        foreach (string id in new[] { "Europe/Riga", "FLE Standard Time" })
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); } catch (TimeZoneNotFoundException) { } catch (InvalidTimeZoneException) { }
        return TimeZoneInfo.Utc;
    }

    private void BuildFrame()
    {
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(38) });
        root.RowDefinitions.Add(new RowDefinition());
        var bar = new Grid { Background = new SolidColorBrush(Color.FromRgb(10, 13, 23)) };
        bar.ColumnDefinitions.Add(new ColumnDefinition());
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var brand = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        brand.Children.Add(new Border { Width = 20, Height = 20, CornerRadius = new CornerRadius(6), Background = new SolidColorBrush(Color.FromRgb(124, 109, 255)), Child = new TextBlock { Text = "1", FontSize = 11, FontWeight = FontWeights.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } });
        brand.Children.Add(new TextBlock { Text = "CHINA#1", FontFamily = new FontFamily("Segoe UI Variable Display"), FontWeight = FontWeights.SemiBold, FontSize = 12, Foreground = Brushes.White, Margin = new Thickness(9, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
        bar.Children.Add(brand);
        Grid.SetColumn(connection, 1); connection.Margin = new Thickness(0, 0, 12, 0); bar.Children.Add(connection);
        var controls = new StackPanel { Orientation = Orientation.Horizontal }; Grid.SetColumn(controls, 2); bar.Children.Add(controls);
        controls.Children.Add(WindowButton("—", () => WindowState = WindowState.Minimized));
        controls.Children.Add(WindowButton("□", () => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized));
        controls.Children.Add(WindowButton("×", Close));
        root.Children.Add(bar);
        Grid.SetRow(web, 1); root.Children.Add(web);
        Content = root;
        SourceInitialized += (_, _) => { int dark = 1; DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 20, ref dark, 4); };
    }

    private System.Windows.Controls.Button WindowButton(string text, Action action)
    {
        var button = new System.Windows.Controls.Button { Content = text, Width = 44, Height = 38, BorderThickness = new Thickness(0), Background = Brushes.Transparent, Foreground = new SolidColorBrush(Color.FromRgb(184, 190, 211)), FontSize = 13, Focusable = false };
        WindowChrome.SetIsHitTestVisibleInChrome(button, true);
        button.Click += (_, _) => action();
        return button;
    }

    private async Task InitializeAsync()
    {
        try
        {
            string data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "China1", "WebView2");
            var environment = await CoreWebView2Environment.CreateAsync(userDataFolder: data);
            await web.EnsureCoreWebView2Async(environment);
            var core = web.CoreWebView2;
            core.SetVirtualHostNameToFolderMapping("china1.local", Path.Combine(AppContext.BaseDirectory, "Web"), CoreWebView2HostResourceAccessKind.DenyCors);
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.IsPasswordAutosaveEnabled = false;
            core.Settings.IsGeneralAutofillEnabled = false;
            core.Settings.AreBrowserAcceleratorKeysEnabled = false;
            core.NavigationStarting += (_, args) => { if (!IsLocal(args.Uri)) args.Cancel = true; };
            core.NewWindowRequested += (_, args) => args.Handled = true;
            core.PermissionRequested += (_, args) => args.State = CoreWebView2PermissionState.Deny;
            core.DownloadStarting += (_, args) => args.Cancel = true;
            core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
            core.WebResourceRequested += (_, args) => { if (!IsLocal(args.Request.Uri)) args.Response = environment.CreateWebResourceResponse(null, 403, "Blocked", ""); };
            core.WebMessageReceived += Receive;
            core.Navigate("https://china1.local/index.html");
        }
        catch (Exception error)
        {
            MessageBox.Show(this, "China#1 could not open its interface. Install or repair Microsoft Edge WebView2 Runtime.\n\n" + error.Message, "China#1", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void Receive(object? sender, CoreWebView2WebMessageReceivedEventArgs args)
    {
        if (!IsLocal(args.Source) || args.WebMessageAsJson.Length > 1_000_000) return;
        try
        {
            using var document = JsonDocument.Parse(args.WebMessageAsJson, new JsonDocumentOptions { MaxDepth = 32 });
            var message = document.RootElement;
            string? type = message.TryGetProperty("type", out var kind) ? kind.GetString() : null;
            switch (type)
            {
                case "ready":
                    ready = true;
                    Post("bootstrap", new { settings, version = "0.1.0", enemyCapabilities = EnemyCapabilities.SuppliedClient, verification = new { fixture = true, staticClient = true, windows = false, liveGame = false } });
                    await DiscoverAsync();
                    break;
                case "discover": await DiscoverAsync(); break;
                case "connect": await ConnectAsync(message.GetProperty("processId").GetInt32()); break;
                case "disconnect": await DisconnectAsync(); break;
                case "saveSettings":
                    settings = (message.GetProperty("settings").Deserialize<China1Settings>(Json) ?? new()).Validate();
                    store.Save(settings);
                    enemyOverlay.Configure(settings.EffectiveEnemyOverlay);
                    Post("settingsSaved", settings);
                    break;
                case "showCharacter": characterPreview.Dock(this); break;
                case "testNotification": ShowNotification("China#1", "Desktop notification preview · local test"); break;
                case "openProfile": OpenProfile(message); break;
            }
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            Post("error", new { message = error.Message });
        }
    }

    private async Task DiscoverAsync()
    {
        var candidates = await observer.DiscoverAsync();
        Post("clients", candidates);
    }

    private async Task ConnectAsync(int processId)
    {
        await DisconnectAsync();
        observationCancellation = new CancellationTokenSource();
        observationTask = observer.ObserveAsync(processId, observationCancellation.Token);
        _ = observationTask.ContinueWith(task =>
        {
            if (task.IsFaulted) Post("status", new { state = "error", message = task.Exception?.GetBaseException().Message });
        }, TaskScheduler.Default);
    }

    private async Task DisconnectAsync()
    {
        observationCancellation?.Cancel();
        if (observationTask is not null) try { await observationTask; } catch (OperationCanceledException) { } catch (Exception) { }
        observationCancellation?.Dispose(); observationCancellation = null; observationTask = null;
    }

    private void ObserverSnapshot(object? sender, GameSnapshot snapshot)
    {
        enemyOverlay.Update(snapshot, settings);
        Post("snapshot", snapshot);
    }

    private void ObserverStatus(object? sender, string status)
    {
        Dispatcher.Invoke(() => { connection.Text = status.StartsWith("Connected", StringComparison.Ordinal) ? "CONNECTED" : "OFFLINE"; connection.Foreground = new SolidColorBrush(status.StartsWith("Connected", StringComparison.Ordinal) ? Color.FromRgb(79, 219, 168) : Color.FromRgb(147, 153, 177)); });
        Post("status", new { state = status.StartsWith("Connected", StringComparison.Ordinal) ? "connected" : status.StartsWith("Observation paused", StringComparison.Ordinal) ? "warning" : "disconnected", message = status });
    }

    private void OpenProfile(JsonElement message)
    {
        string? name = message.TryGetProperty("name", out var n) ? n.GetString() : null;
        string? server = message.TryGetProperty("server", out var s) ? s.GetString() : null;
        if (string.IsNullOrWhiteSpace(name) || name.Equals("Unknown", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("A received character name is required.");
        string service = server switch { "main" => "server1", "sub1" => "server1", "sub2" => "server1", _ => "server1" };
        string url = $"https://bless.gs/en/index.php?page=info&act=getchar&name={Uri.EscapeDataString(name)}&serv={service}";
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }

    private void ShowNotification(string title, string detail)
    {
        var popup = new Window { Width = 360, Height = 112, WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, ShowInTaskbar = false, Topmost = true, Opacity = settings.EffectiveNotifications.Opacity, WindowStartupLocation = WindowStartupLocation.Manual };
        var area = SystemParameters.WorkArea; popup.Left = area.Right - popup.Width - 24; popup.Top = area.Bottom - popup.Height - 24;
        popup.Content = new Border { Background = new SolidColorBrush(Color.FromRgb(13, 17, 29)), BorderBrush = new SolidColorBrush(Color.FromRgb(124, 109, 255)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Padding = new Thickness(18), Child = new StackPanel { Children = { new TextBlock { Text = title, FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White }, new TextBlock { Text = detail, FontSize = 12, Foreground = new SolidColorBrush(Color.FromRgb(158, 166, 191)), Margin = new Thickness(0, 8, 0, 0) } } } };
        popup.Show();
        _ = Task.Delay(TimeSpan.FromSeconds(settings.EffectiveNotifications.DurationSeconds)).ContinueWith(_ => Dispatcher.Invoke(popup.Close));
    }

    private void Post(string type, object? payload)
    {
        if (!ready) return;
        Dispatcher.InvokeAsync(() => { if (web.CoreWebView2 is not null) web.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new { type, payload }, Json)); });
    }

    private static bool IsLocal(string value) => Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == "https" && uri.Host == "china1.local";

    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}
