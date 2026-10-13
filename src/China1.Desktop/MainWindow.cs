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
    private readonly MetricOverlayWindow xpOverlay = new("XP / hour");
    private readonly MetricOverlayWindow dpsOverlay = new("DPS");
    private readonly CharacterPreviewWindow characterPreview = new();
    private readonly XpSessionTracker xpTracker = new();
    private readonly DpsSessionTracker dpsTracker = new();
    private readonly BossTrackerStore bossStore;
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
        string bossPath = Path.Combine(AppContext.BaseDirectory, "Web", "data", "boss-catalogue.json");
        eventSchedule = File.Exists(eventPath) ? EventSchedule.Load(eventPath) : new EventSchedule([]);
        bossStore = new BossTrackerStore(bossPath);
        reminderTimer = new DispatcherTimer(TimeSpan.FromSeconds(15), DispatcherPriority.Background, (_, _) => Safe("reminders", CheckReminders), Dispatcher);
        Title = "China#1"; Width = 1220; Height = 790; MinWidth = 820; MinHeight = 570;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.CanResize;
        Background = new SolidColorBrush(Color.FromRgb(6, 8, 15));
        WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = 38, ResizeBorderThickness = new Thickness(7), CornerRadius = new CornerRadius(0), GlassFrameThickness = new Thickness(0), UseAeroCaptionButtons = false });
        BuildFrame();
        xpOverlay.Moved += (x, y) => Safe("xp-overlay-position", () => SaveOverlayPosition(true, x, y));
        dpsOverlay.Moved += (x, y) => Safe("dps-overlay-position", () => SaveOverlayPosition(false, x, y));
        observer.Snapshot += ObserverSnapshot;
        observer.Status += ObserverStatus;
        Loaded += async (_, _) =>
        {
            try
            {
                reminderTimer.Start();
                enemyOverlay.Configure(settings.EffectiveEnemyOverlay);
                xpOverlay.Configure(settings.EffectiveXpOverlay);
                dpsOverlay.Configure(settings.EffectiveDpsOverlay);
                await InitializeAsync();
            }
            catch (Exception error) when (error is not OutOfMemoryException) { Report("initialize", error); }
        };
        Closed += async (_, _) =>
        {
            reminderTimer.Stop();
            try
            {
                observationCancellation?.Cancel();
                if (observationTask is not null) try { await observationTask; } catch (OperationCanceledException) { } catch (Exception error) { CrashLog.Write("observer-close", error); }
                await observer.DisposeAsync();
                enemyOverlay.Close(); xpOverlay.DisposeOverlay(); dpsOverlay.DisposeOverlay(); characterPreview.Close(); web.Dispose();
            }
            catch (Exception error) when (error is not OutOfMemoryException) { CrashLog.Write("window-close", error); }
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
        foreach (var timer in bossStore.Tracker.Timers(DateTimeOffset.UtcNow).Where(value => value.StartsAt is not null))
        {
            DateTimeOffset notifyAt = timer.StartsAt!.Value.AddMinutes(-settings.EffectiveNotifications.LeadMinutes);
            if (Math.Abs((DateTimeOffset.UtcNow - notifyAt).TotalSeconds) > 30) continue;
            string key = $"boss:{timer.Boss.Id}:{timer.Server}:{timer.KilledAt.UtcTicks}";
            if (!deliveredNotifications.Add(key)) continue;
            ShowNotification(timer.Boss.Name, $"{timer.Boss.Map} · {timer.Server} · due in {settings.EffectiveNotifications.LeadMinutes} min");
            notificationLedger.Save(deliveredNotifications);
        }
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
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            CrashLog.Write("webview", error);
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
                    Post("bootstrap", new { settings, version = "0.2.0", enemyCapabilities = EnemyCapabilities.SuppliedClient, verification = new { fixture = true, staticClient = true, windows = false, liveGame = false } });
                    PostBossState();
                    await DiscoverAsync();
                    break;
                case "discover": await DiscoverAsync(); break;
                case "connect": await ConnectAsync(message.GetProperty("processId").GetInt32()); break;
                case "disconnect": await DisconnectAsync(); break;
                case "saveSettings":
                    settings = (message.GetProperty("settings").Deserialize<China1Settings>(Json) ?? new()).Validate();
                    store.Save(settings);
                    enemyOverlay.Configure(settings.EffectiveEnemyOverlay);
                    xpOverlay.Configure(settings.EffectiveXpOverlay);
                    dpsOverlay.Configure(settings.EffectiveDpsOverlay);
                    Post("settingsSaved", settings);
                    break;
                case "recordBoss":
                    bossStore.Tracker.Record(message.GetProperty("bossId").GetString() ?? "", message.GetProperty("server").GetString() ?? "Main", DateTimeOffset.UtcNow);
                    bossStore.Save(); PostBossState(); break;
                case "undoBoss":
                    if (bossStore.Tracker.Undo(message.GetProperty("id").GetString() ?? "")) bossStore.Save();
                    PostBossState(); break;
                case "resetXp": xpTracker.Reset(); Post("metrics", new { xp = xpTracker.Snapshot(DateTimeOffset.UtcNow), dps = dpsTracker.Snapshot(DateTimeOffset.UtcNow) }); break;
                case "resetDps": dpsTracker.Reset(); Post("metrics", new { xp = xpTracker.Snapshot(DateTimeOffset.UtcNow), dps = dpsTracker.Snapshot(DateTimeOffset.UtcNow) }); break;
                case "showCharacter": characterPreview.Dock(this); break;
                case "testNotification": ShowNotification("China#1", "Desktop notification preview · local test"); break;
                case "openProfile": OpenProfile(message); break;
            }
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            Report("bridge", error);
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
        var token = observationCancellation.Token;
        observationTask = Task.Run(() => observer.ObserveAsync(processId, token), token);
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
        if (Dispatcher.HasShutdownStarted) return;
        _ = Dispatcher.BeginInvoke(() => Safe("snapshot", () =>
        {
            var xp = xpTracker.Observe(snapshot.SessionId, snapshot.Character.Value, snapshot.ObservedAt);
            var dps = dpsTracker.Observe(snapshot.SessionId, snapshot.Damage.Value ?? [], snapshot.ObservedAt);
            enemyOverlay.Update(snapshot, settings);
            xpOverlay.UpdateXp(xp); dpsOverlay.UpdateDps(dps);
            xpOverlay.Configure(settings.EffectiveXpOverlay); dpsOverlay.Configure(settings.EffectiveDpsOverlay);
            Post("snapshot", snapshot);
            Post("metrics", new { xp, dps });
        }), DispatcherPriority.Background);
    }

    private void PostBossState() => Post("bossState", new
    {
        kills = bossStore.Tracker.Kills,
        timers = bossStore.Tracker.Timers(DateTimeOffset.UtcNow)
    });

    private void SaveOverlayPosition(bool xp, double x, double y)
    {
        settings = xp
            ? settings with { XpOverlay = settings.EffectiveXpOverlay with { X = x, Y = y } }
            : settings with { DpsOverlay = settings.EffectiveDpsOverlay with { X = x, Y = y } };
        store.Save(settings);
        Post("settingsSaved", settings);
    }

    private void ObserverStatus(object? sender, string status)
    {
        if (Dispatcher.HasShutdownStarted) return;
        _ = Dispatcher.BeginInvoke(() => Safe("observer-status", () =>
        {
            connection.Text = status.StartsWith("Connected", StringComparison.Ordinal) ? "CONNECTED" : "OFFLINE";
            connection.Foreground = new SolidColorBrush(status.StartsWith("Connected", StringComparison.Ordinal) ? Color.FromRgb(79, 219, 168) : Color.FromRgb(147, 153, 177));
            Post("status", new { state = status.StartsWith("Connected", StringComparison.Ordinal) ? "connected" : status.StartsWith("Observation paused", StringComparison.Ordinal) ? "warning" : "disconnected", message = status });
        }), DispatcherPriority.Background);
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
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(settings.EffectiveNotifications.DurationSeconds) };
        timer.Tick += (_, _) => { timer.Stop(); if (popup.IsVisible) popup.Close(); };
        popup.Closed += (_, _) => timer.Stop();
        timer.Start();
    }

    private void Post(string type, object? payload)
    {
        if (!ready || Dispatcher.HasShutdownStarted) return;
        if (Dispatcher.CheckAccess())
        {
            try { if (web.CoreWebView2 is not null) web.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new { type, payload }, Json)); }
            catch (Exception error) when (error is not OutOfMemoryException) { CrashLog.Write("web-post", error); }
            return;
        }
        _ = Dispatcher.BeginInvoke(() => Post(type, payload), DispatcherPriority.Background);
    }

    private void Safe(string area, Action action)
    {
        try { action(); }
        catch (Exception error) when (error is not OutOfMemoryException) { Report(area, error); }
    }

    private void Report(string area, Exception error)
    {
        CrashLog.Write(area, error);
        Post("error", new { message = $"{area} failed: {error.Message}", log = CrashLog.Pathname });
    }

    private static bool IsLocal(string value) => Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == "https" && uri.Host == "china1.local";

    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}
