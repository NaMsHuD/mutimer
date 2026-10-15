using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using System.Windows.Controls;
using System.Windows.Shell;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Linq;
using System.Windows.Media.Imaging;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Forms = System.Windows.Forms;

namespace MuTimer;

public static class Program
{
    [STAThread]
    public static void Main(){using var instance=new Mutex(true,"Local\\MuTimer.Desktop",out bool created);if(!created){MessageBox.Show("MuTimer is already running. Open it from its tray icon.","MuTimer");return;}try{new Application().Run(new TimerWindow());}finally{instance.ReleaseMutex();}}
}
public sealed class TimerWindow : Window
{
    private readonly WebView2 web = new();
    private readonly TextBlock captionServer=new(){Text="Not connected",Foreground=new SolidColorBrush(Color.FromRgb(164,151,193)),FontSize=11,VerticalAlignment=VerticalAlignment.Center};
    private readonly string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MuTimer");
    private string StatePath => Path.Combine(folder, "state.json");
    private string AlertsPath => Path.Combine(folder, "alerts.json");
    private readonly Forms.NotifyIcon tray;
    private readonly DispatcherTimer poll;
    private readonly DesktopStateSession session;
    private LoadResult initial => session.Initial;
    private readonly HashSet<string> delivered;
    private readonly HashSet<string> eventDelivered;
    private readonly EventSchedule eventSchedule;
    private bool eventAlertsBlocked;
    private System.Media.SoundPlayer? sound;
    private MediaPlayer? compressedSound;
    private long soundGeneration;
    private XpOverlay? xpOverlay, dpsOverlay;
    private QuestOverlay? questOverlay;
    private QuestSourceWindow? questSource;
    private int questReading;
    private CharacterCompanion? character;
    private readonly DesktopPopupManager popups;
    private readonly DeathPopupManager deathPopups;
    private readonly PacketReceiveFeed packetFeed;
    private int connectedPid;
    private string? gameExecutable;
    private readonly GlobalShortcuts shortcuts;
    private string? lastDpsBackdropStatus;
    private JsonElement? latestPlayerObservation;
    private long latestPlayerObservationAt;
    private string? gameFolder;
    private readonly SemaphoreSlim connectionGate=new(1,1);
    private int combatTarget = -2;
    private JsonElement? latest => session.Current;
    private bool alertsBlocked, quitting, ready, alertsAreMuted;
    private TaskCompletionSource<bool>? flushing;
    private string? flushId;
    private CancellationTokenSource? clientCancellation;
    private Task? clientTask;
    private readonly LuckyLeaderboardFeed luckyLeaderboard=new();
    private LuckyLeaderboardWindow? luckySource;
    private bool luckyPolling;
    public TimerWindow()
    {
        Title = "MuTimer 0.13.9 · Asgard"; Width = 1080; Height = 760; MinWidth = 740; MinHeight = 520;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        web.DefaultBackgroundColor=System.Drawing.Color.FromArgb(12,9,20);
        WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.CanResize;Background=new SolidColorBrush(Color.FromRgb(12,9,20));
        WindowChrome.SetWindowChrome(this,new WindowChrome{CaptionHeight=32,ResizeBorderThickness=new Thickness(6),GlassFrameThickness=new Thickness(0),CornerRadius=new CornerRadius(0),UseAeroCaptionButtons=false});
        Icon = BitmapFrame.Create(new Uri(Path.Combine(AppContext.BaseDirectory, "Assets", "mutimer.ico")));
        CreateWindowFrame();
        session = new DesktopStateSession(StatePath);
        (delivered, alertsBlocked) = Storage.LoadAlerts(AlertsPath);
        (eventDelivered, eventAlertsBlocked) = Storage.LoadAlerts(Path.Combine(folder, "event-alerts.json"));
        eventSchedule = EventSchedule.Load(Path.Combine(AppContext.BaseDirectory, "Web", "event-catalogue.json"));
        tray = new Forms.NotifyIcon { Text = "MuTimer · created by namshud", Icon = new System.Drawing.Icon(Path.Combine(AppContext.BaseDirectory, "Assets", "mutimer.ico")), Visible = true, ContextMenuStrip = new Forms.ContextMenuStrip() };
        tray.ContextMenuStrip.Items.Add("Open MuTimer", null, (_, _) => Dispatcher.Invoke(Open));
        tray.ContextMenuStrip.Items.Add("Quit", null, (_, _) => Dispatcher.InvokeAsync(Quit));
        tray.DoubleClick += (_, _) => Dispatcher.Invoke(Open);
        popups=new DesktopPopupManager(Send);deathPopups=new DeathPopupManager(Send);
        packetFeed=new PacketReceiveFeed(value=>Dispatcher.BeginInvoke(new Action(()=>{if(!quitting&&(value is not PacketDeath death||packetFeed?.IsCurrent(death)==true))Send(value);})));
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged+=DisplaysChanged;
        shortcuts=new GlobalShortcuts(this,Open,ToggleDpsOverlay);
        poll = new DispatcherTimer(TimeSpan.FromSeconds(2), DispatcherPriority.Background, (_, _) => { Alerts(); EventAlerts(); _=PollLucky(); }, Dispatcher);
        Loaded += async (_, _) => await Initialize();
        Closing += (_, args) => { if (quitting) return; args.Cancel = true; if (ready) Hide(); else _ = Quit(); };
        Closed += (_, _) => { packetFeed.Dispose();clientCancellation?.Cancel(); poll.Stop();luckyLeaderboard.Dispose();luckySource?.DisposeWindow();questSource?.DisposeWindow();questOverlay?.DisposeOverlay();Microsoft.Win32.SystemEvents.DisplaySettingsChanged-=DisplaysChanged; character?.DisposeWindow();popups.Dispose();deathPopups.Dispose();shortcuts.Dispose(); xpOverlay?.DisposeOverlay(); dpsOverlay?.DisposeOverlay(); sound?.Dispose(); compressedSound?.Close(); tray.Icon?.Dispose(); tray.Dispose(); web.Dispose(); };
    }
    private void CreateWindowFrame()
    {
        var root=new Grid();root.RowDefinitions.Add(new RowDefinition{Height=new GridLength(32)});root.RowDefinitions.Add(new RowDefinition());
        var bar=new Grid{Background=new SolidColorBrush(Color.FromRgb(19,15,31))};bar.ColumnDefinitions.Add(new ColumnDefinition());bar.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});bar.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        var brand=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(12,0,16,0),VerticalAlignment=VerticalAlignment.Center};brand.Children.Add(new System.Windows.Controls.Image{Source=Icon,Width=16,Height=16,Margin=new Thickness(0,0,8,0)});brand.Children.Add(new TextBlock{Text="MuTimer 0.13.9",Foreground=new SolidColorBrush(Color.FromRgb(227,216,255)),FontSize=12});bar.Children.Add(brand);
        Grid.SetColumn(captionServer,1);captionServer.Margin=new Thickness(0,0,12,0);bar.Children.Add(captionServer);
        var controls=new StackPanel{Orientation=Orientation.Horizontal};Grid.SetColumn(controls,2);bar.Children.Add(controls);
        Button Control(string label,string hint,Action action){var button=new Button{Content=label,ToolTip=hint,Width=42,Height=32,Foreground=new SolidColorBrush(Color.FromRgb(205,191,235)),Background=Brushes.Transparent,BorderThickness=new Thickness(0),FontSize=14,Focusable=false};button.Template=(ControlTemplate)System.Windows.Markup.XamlReader.Parse("<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'><Border x:Name='frame' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' Background='{TemplateBinding Background}'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='frame' Property='Background' Value='#352347'/></Trigger><Trigger Property='IsPressed' Value='True'><Setter TargetName='frame' Property='Background' Value='#4E306B'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");WindowChrome.SetIsHitTestVisibleInChrome(button,true);button.Click+=(_,_)=>action();controls.Children.Add(button);return button;}
        Control("−","Minimize",()=>WindowState=WindowState.Minimized);var maximize=Control("□","Maximize / restore",()=>WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized);Control("×","Hide to tray",Close);
        StateChanged+=(_,_)=>{maximize.Content=WindowState==WindowState.Maximized?"❐":"□";root.Margin=WindowState==WindowState.Maximized?new Thickness(7):new Thickness(0);};
        root.Children.Add(bar);Grid.SetRow(web,1);root.Children.Add(web);Content=root;
        SourceInitialized+=(_,_)=>{int dark=1,noBorder=unchecked((int)0xfffffffe);var hwnd=new WindowInteropHelper(this).Handle;DwmSetWindowAttribute(hwnd,20,ref dark,4);DwmSetWindowAttribute(hwnd,34,ref noBorder,4);};
    }
    [DllImport("dwmapi.dll")]private static extern int DwmSetWindowAttribute(IntPtr window,int attribute,ref int value,int size);
    private static bool Local(string value) => Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == "https" && uri.Host == "mutimer.local";
    private async Task Initialize()
    {
        try
        {
            var environment = await CoreWebView2Environment.CreateAsync(userDataFolder: Path.Combine(folder, "WebView2"));
            await web.EnsureCoreWebView2Async(environment);
            var core = web.CoreWebView2;
            core.SetVirtualHostNameToFolderMapping("mutimer.local", Path.Combine(AppContext.BaseDirectory, "Web"), CoreWebView2HostResourceAccessKind.DenyCors);
            core.Settings.AreDevToolsEnabled = false; core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.IsPasswordAutosaveEnabled = false; core.Settings.IsGeneralAutofillEnabled = false;
            core.NavigationStarting += (_, args) => { if (!Local(args.Uri)) args.Cancel = true; };
            core.NewWindowRequested += (_, args) => args.Handled = true;
            core.PermissionRequested += (_, args) => args.State = CoreWebView2PermissionState.Deny;
            core.DownloadStarting += (_, args) => args.Cancel = true;
            core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
            core.WebResourceRequested += (_, args) => { if (!Local(args.Request.Uri)) args.Response = environment.CreateWebResourceResponse(null, 403, "External requests disabled", ""); };
            core.WebMessageReceived += Receive;
            core.ProcessFailed += (_, _) => MessageBox.Show(this, "The app display stopped. Quit from the tray and reopen it; saved data is preserved.", "MuTimer");
            core.Navigate("https://mutimer.local/index.html");
        }
        catch (Exception error)
        {
            var text = "MuTimer could not open: " + error.Message + "\n\nInstall or repair Microsoft Edge WebView2 Runtime if it is missing, and extract the entire ZIP folder.";
            MessageBox.Show(this, text, "MuTimer");
            Content = new System.Windows.Controls.Button { Content = "Open official WebView2 download", Command = null };
            ((System.Windows.Controls.Button)Content).Click += (_, _) => Process.Start(new ProcessStartInfo("https://developer.microsoft.com/en-us/microsoft-edge/webview2/") { UseShellExecute = true });
        }
    }
    private void Send(object value) { if (ready && web.CoreWebView2 is not null) web.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(value)); }
    private async void Receive(object? sender, CoreWebView2WebMessageReceivedEventArgs args)
    {
        if (!Local(args.Source)) return;
        try
        {
            if (args.WebMessageAsJson.Length > 4 * 1024 * 1024) throw new InvalidDataException("State is too large.");
            using var doc = JsonDocument.Parse(args.WebMessageAsJson, new JsonDocumentOptions { MaxDepth = 64 });
            var message = doc.RootElement;
            switch (message.GetProperty("type").GetString())
            {
                case "ready": ready = true; Send(new { type = "stateLoaded", payload = initial.State, error = initial.Warning, storageBlocked = session.Blocked }); break;
                case "stateAccepted":
                    var archive = session.Accept(message.GetProperty("payload"), message.TryGetProperty("fromBackup", out var fromBackup) && fromBackup.GetBoolean());
                    if (latest is not null && latest.Value.GetProperty("settings").TryGetProperty("topmost", out var topmost)) Topmost = topmost.GetBoolean();
                    ConfigureOverlay(); ConfigureMute();ConfigureCompanions();
                    Send(new{type="displayInfo",monitors=DesktopWindows.Displays()});
                    Send(new { type = "storageReady", archive, message = "Storage ready · timers can be saved on this PC" });
                    if (alertsBlocked) Send(new { type = "alertError", message = "Reminder history is unreadable. Background reminders are paused; timer saving still works." });
                    break;
                case "stateRejected": session.Reject(message.TryGetProperty("reason", out var reason) ? reason.GetString() ?? "Saved data was rejected." : "Saved data was rejected."); await StopClient(); break;
                case "retryStorage":
                    await StopClient(); var reloaded = session.Reload();
                    Send(new { type = "stateLoaded", payload = reloaded.State, error = reloaded.Warning, storageBlocked = reloaded.Blocked }); break;
                case "loadStorageBackup":
                    await StopClient(); Send(new { type = "stateLoaded", payload = session.Backup(), fromBackup = true }); break;
                case "startFreshStorage":
                    await StopClient(); var recovery = session.StartFresh(message.GetProperty("payload"));
                    Send(new { type = "stateLoaded", payload = session.Current });
                    Send(new { type = "storageRecovery", archive = recovery }); break;
                case "saveState":
                    session.Save(message.GetProperty("payload"));
                    ConfigureOverlay(); ConfigureMute();ConfigureCompanions();
                    Send(new { type = "stateSaved" }); break;
                case "setTopmost": Topmost = message.GetProperty("enabled").GetBoolean(); break;
                case "setCompact": Width = message.GetProperty("enabled").GetBoolean() ? 820 : 1080; Height = message.GetProperty("enabled").GetBoolean() ? 620 : 760; break;
                case "refreshClients": Send(new { type = "clientList", clients = await Task.Run(BlessProcessClient.Discover) }); break;
                case "showQuestSource":questSource??=new QuestSourceWindow(this,Path.Combine(folder,"QuestBrowser"),Send);questSource.Show();questSource.Activate();questSource.Refresh();break;
                case "questOverlayMetrics":if(questOverlay?.IsVisible==true)questOverlay.Update(message.GetProperty("payload"));break;
                case "resetQuestOverlay":questOverlay?.RestorePosition(SystemParameters.WorkArea.Right-370,SystemParameters.WorkArea.Top+160);break;
                case "refreshLucky":await PollLucky(true);break;
                case "showLuckySource":luckySource??=new LuckyLeaderboardWindow(this,Path.Combine(folder,"LuckyBrowser"),Send);luckySource.Show();luckySource.Activate();break;
                case "connectClient": await ConnectClient(message.GetProperty("pid").GetInt32()); break;
                case "disconnectClient": await StopClient(); Send(new { type = "clientStatus", status = "disconnected", message = "Client disconnected · automatic observations paused" }); break;
                case "showDeathPopup":
                    if(!session.Ready||session.Blocked||!latest.HasValue)break;
                    deathPopups.Configure(latest.Value);bool automatic=message.GetProperty("automatic").GetBoolean();
                    if(automatic&&(alertsAreMuted||CompanionConfig.Quiet(latest.Value,DateTimeOffset.UtcNow)||!CompanionConfig.Flag(CompanionConfig.Group(latest.Value,"notifications"),"enabled",true)))break;
                    if(deathPopups.Show(message.GetProperty("id").GetString()!,automatic)&&automatic&&CompanionConfig.Flag(CompanionConfig.Group(latest.Value,"deaths"),"sound"))PlaySound("mob");break;
                case "closeDeathPopup":deathPopups.Close();break;
                case "testNotification":Notify("MuTimer notification preview","Ancient Lord E · Dungeon 1 (Main) · spawn estimate · test only",true);if(latest.HasValue&&latest.Value.GetProperty("settings").GetProperty("audio").GetBoolean())PlaySound("mob",true);break;
                case "showCharacter":ConfigureCompanions();if(!message.GetProperty("enabled").GetBoolean())character?.Hide();break;
                case "chooseSound": ChooseSound(SoundKind(message)); break;
                case "previewSound": PlaySound(SoundKind(message),true); break;
                case "overlayMetrics":
                    var overlay = message.TryGetProperty("kind", out var kind) && kind.GetString() == "dps" ? dpsOverlay : xpOverlay;
                    if (overlay is not null && overlay.IsVisible) overlay.Update(message.GetProperty("payload")); break;
                case "resetOverlayPosition":
                    if (message.GetProperty("kind").GetString() == "dps") dpsOverlay?.RestorePosition(SystemParameters.WorkArea.Right - 346, SystemParameters.WorkArea.Top + 285);
                    else xpOverlay?.RestorePosition(SystemParameters.WorkArea.Right - 346, SystemParameters.WorkArea.Top + 20); break;
                case "combatTarget": var selectedTarget=message.GetProperty("id").GetInt32(); if(selectedTarget is < -2 or > 32767)throw new ArgumentException("Invalid target."); Interlocked.Exchange(ref combatTarget,selectedTarget); break;
                case "notification":
                    if (!session.Ready || session.Blocked) break;
                    var title = message.GetProperty("title").GetString() ?? "MuTimer";
                    var body = message.GetProperty("message").GetString() ?? "";
                    if (title.Length > 64 || body.Length > 500) throw new InvalidDataException("Invalid notification.");
                    Notify(title,body);
                    if (message.GetProperty("audio").GetBoolean()) PlaySound(SoundKind(message));
                    break;
                case "sightingAlert":
                    if (!session.Ready || session.Blocked) break;
                    var sighting = message.GetProperty("message").GetString() ?? "Favorite boss in game view";
                    if (sighting.Length > 200) throw new InvalidDataException("Invalid sighting alert.");
                    if (!message.TryGetProperty("notification",out var notify)||notify.GetBoolean()) Notify("Favorite boss in view",sighting);
                    bool beep=message.TryGetProperty("beep",out var b)&&b.GetBoolean();
                    double length=beep?PlaySound("favorite"):0;
                    if (message.GetProperty("audio").GetBoolean()) {if(beep)_=PlaySightingAfterBeep(length,soundGeneration);else PlaySound("sighting");}
                    break;
                case "copyText":
                    string copied = message.GetProperty("text").GetString() ?? "";
                    // A bounded Dungeon report can include 400 monster records.
                    if (copied.Length > 256 * 1024 || copied.IndexOf('\0') >= 0) throw new InvalidDataException("Invalid summary.");
                    System.Windows.Clipboard.SetText(copied); break;
                case "exportBackup": Export(message.GetProperty("payload")); break;
                case "flushComplete": if (message.GetProperty("requestId").GetString() == flushId) flushing?.TrySetResult(true); break;
            }
        }
        catch (Exception error)
        {
            string? operation = null;
            try { using var failed = JsonDocument.Parse(args.WebMessageAsJson); operation = failed.RootElement.GetProperty("type").GetString(); } catch { }
            if (operation is "refreshClients" or "connectClient" or "disconnectClient")
                Send(new { type = "clientStatus", status = "disconnected", message = "Game connection failed: " + error.Message });
            else if (operation is "refreshLucky" or "showLuckySource" or "showDeathPopup" or "closeDeathPopup" or "testNotification" or "showCharacter" or "copyText" or "exportBackup" or "setTopmost" or "setCompact" or "sightingAlert" or "chooseSound" or "previewSound" or "notification" or "overlayMetrics" or "resetOverlayPosition" or "combatTarget")
                Send(new { type = "operationError", message = error.Message });
            else { session.Reject(error.Message); await StopClient(); Send(new { type = "storageError", message = error.Message, path = StatePath }); }
        }
    }
    private async Task StopClient(){await connectionGate.WaitAsync();try{await StopClientCore();}finally{connectionGate.Release();}}
    private async Task ConnectClient(int pid){await connectionGate.WaitAsync();try{await ConnectClientCore(pid);}finally{connectionGate.Release();}}
    private async Task PollLucky(bool force=false)
    {
        if(!ready||!session.Ready||session.Blocked||luckyPolling||quitting)return;
        if(luckySource?.Ready==true){luckySource.Refresh(force);return;}
        luckyPolling=true;try{var result=await luckyLeaderboard.Refresh(force);if(result is not null&&!quitting)Send(result);}catch(Exception error){if(!quitting)Send(new{type="luckyRanking",status="error",error=error.Message});}finally{luckyPolling=false;}
    }
    private async Task StopClientCore()
    {
        connectedPid=0;gameExecutable=null;packetFeed.Configure(0,null,false);
        gameFolder=null;character?.SetGameFolder(null);latestPlayerObservation=null;character?.UpdatePlayer(null);captionServer.Text="Not connected";
        clientCancellation?.Cancel();
        if (clientTask is not null) await clientTask;
        clientCancellation?.Dispose(); clientCancellation = null; clientTask = null;
    }
    private async Task ConnectClientCore(int pid)
    {
        if (!session.Ready || session.Blocked) { Send(new { type = "clientStatus", status = "disconnected", message = "Storage is not ready: " + (session.Error ?? "initialization is still running") }); return; }
        await StopClientCore();
        connectedPid=pid;
        clientCancellation = new CancellationTokenSource(); var cancellation = clientCancellation.Token;
        Send(new { type = "clientStatus", status = "connecting", message = "Checking the installed client build…" });
        clientTask = Task.Run(async () => {
            void Publish(object value) => Dispatcher.BeginInvoke(new Action(() => {
                if(quitting||cancellation.IsCancellationRequested)return;
                var data=JsonSerializer.SerializeToElement(value);
                if(data.GetProperty("type").GetString()=="clientFiles"){gameFolder=data.GetProperty("folder").GetString();gameExecutable=Path.Combine(gameFolder!,"Main.exe");ConfigurePacketFeed();character?.SetGameFolder(gameFolder);return;}
                if(data.TryGetProperty("server",out var server)){captionServer.Text=server.ValueKind==JsonValueKind.Object?server.GetProperty("realm").GetString()+" · "+server.GetProperty("label").GetString():"Server unreadable";}
                if(data.GetProperty("type").GetString()=="characterPose"){character?.UpdatePose(data);return;}
                if(data.GetProperty("type").GetString()=="playerObservation"){latestPlayerObservationAt=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();latestPlayerObservation=!data.GetProperty("world_active").GetBoolean()||data.GetProperty("player").ValueKind==JsonValueKind.Null?null:data.GetProperty("player").Clone();character?.UpdatePlayer(latestPlayerObservation);}
                Send(data);
            }));
            using var client = new BlessProcessClient(Publish,()=>Volatile.Read(ref combatTarget),packetContext:packetFeed.Context,questEnabled:()=>Volatile.Read(ref questReading)!=0);
            try { await client.RunAsync(pid, cancellation); }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
            catch (Exception error) { Publish(new { type = "clientStatus", status = "disconnected", message = "Observation stopped: " + error.Message }); }
            finally{_=Dispatcher.BeginInvoke(new Action(()=>{if(connectedPid==pid&&!cancellation.IsCancellationRequested){connectedPid=0;gameExecutable=null;ConfigurePacketFeed();}}));}
        });
    }
    private void Export(JsonElement payload)
    {
        var dialog = new Microsoft.Win32.SaveFileDialog { FileName = "MuTimer-backup.json", Filter = "JSON backup (*.json)|*.json", AddExtension = true };
        if (dialog.ShowDialog(this) != true) return;
        foreach (var path in new[] { StatePath, StatePath + ".bak", AlertsPath, AlertsPath + ".bak" })
            if (Path.GetFullPath(path).Equals(Path.GetFullPath(dialog.FileName), StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Choose an export location outside the active app files.");
        var original = File.Exists(StatePath) ? StatePath : StatePath + ".bak";
        File.WriteAllBytes(dialog.FileName, payload.ValueKind == JsonValueKind.Null ? File.ReadAllBytes(original) : JsonSerializer.SerializeToUtf8Bytes(payload));
    }
    private static string ServerSuffix(JsonElement timer)=>timer.TryGetProperty("server",out var server)?server.GetString() switch {"main"=>" (Main)","sub1"=>" (Sub1)","sub2"=>" (Sub2)",_=>" (Unassigned)"}:" (Unassigned)";
    private void DisplaysChanged(object? sender,EventArgs args)=>Dispatcher.BeginInvoke(new Action(()=>{if(quitting)return;Send(new{type="displayInfo",monitors=DesktopWindows.Displays()});popups.RefreshPlacement();questOverlay?.RestorePosition(questOverlay.Left,questOverlay.Top);character?.RefreshPlacement();dpsOverlay?.RestorePosition(dpsOverlay.Left,dpsOverlay.Top);xpOverlay?.RestorePosition(xpOverlay.Left,xpOverlay.Top);}));
    private void ToggleDpsOverlay()
    {
        if(latest is null||!session.Ready||session.Blocked)return;
        try{var node=System.Text.Json.Nodes.JsonNode.Parse(latest.Value.GetRawText())!;bool enabled=!node["settings"]!["dpsOverlay"]!.GetValue<bool>();node["settings"]!["dpsOverlay"]=enabled;session.Save(JsonSerializer.SerializeToElement(node));ConfigureOverlay();Send(new{type="dpsOverlayChanged",enabled});}
        catch(Exception error){Send(new{type="operationError",message="DPS overlay shortcut: "+error.Message});}
    }
    private void ConfigureCompanions()
    {
        if(latest is null||!session.Ready||session.Blocked)return;
        ConfigurePacketFeed();
        deathPopups.Configure(latest.Value);popups.Configure(latest.Value);
        try{shortcuts.Configure(CompanionConfig.Flag(CompanionConfig.Group(latest.Value,"appearance"),"globalShortcuts"));}catch(Exception e){Send(new{type="globalShortcutFailure",message=e.Message});}
        try{shortcuts.ConfigureDps(CompanionConfig.Flag(CompanionConfig.Group(latest.Value,"dps"),"shortcut"));}catch(Exception e){Send(new{type="dpsShortcutFailure",message=e.Message});}
        var c=CompanionConfig.Group(latest.Value,"character");
        if(CompanionConfig.Flag(c,"enabled")&&character is null)character=new CharacterCompanion(this,folder,Send);
        character?.SetGameFolder(gameFolder);character?.Configure(latest.Value);character?.UpdatePlayer(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()-latestPlayerObservationAt<=5000?latestPlayerObservation:null);
    }
    private void ConfigurePacketFeed()
    {
        bool enabled=latest.HasValue&&session.Ready&&!session.Blocked&&CompanionConfig.Flag(CompanionConfig.Group(latest.Value,"deaths"),"enabled")&&CompanionConfig.Flag(CompanionConfig.Group(latest.Value,"deaths"),"packetCapture");
        packetFeed.Configure(connectedPid,gameExecutable,enabled);
    }
    private void Notify(string title,string text,bool preview=false)
    {
        if(!session.Ready||session.Blocked||latest is null)return;
        if(!preview&&(alertsAreMuted||CompanionConfig.Quiet(latest.Value,DateTimeOffset.UtcNow)))return;
        try{popups.Show(title,text,preview);}catch(Exception error){tray.ShowBalloonTip(6000,title,text,Forms.ToolTipIcon.None);Send(new{type="operationError",message="Custom popup unavailable; using Windows notification: "+error.Message});}
    }
    private void Alerts()
    {
        if(!session.Ready||session.Blocked||alertsBlocked||quitting||latest is null)return;
        try{
            var due=ReminderPlanner.Bosses(latest.Value,DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),delivered);if(due.Count==0)return;
            var pending=new HashSet<string>(delivered,StringComparer.Ordinal);foreach(var notice in due)pending.Add(notice.Key);
            ReminderPlanner.Prune(pending,DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());Storage.SaveAlerts(AlertsPath,pending);delivered.Clear();delivered.UnionWith(pending);
            if(due.Count>4)Notify("Boss reminders",due.Count+" respawn estimates need attention · spawns unconfirmed");else foreach(var notice in due)Notify(notice.Title,notice.Body);
            if(latest.Value.GetProperty("settings").GetProperty("audio").GetBoolean())PlaySound();
            foreach(var notice in due)Send(new{type="alert",message=notice.Body});
        }catch(Exception error){alertsBlocked=true;Send(new{type="alertError",message="Reminders paused: "+error.Message});}
    }
    private void EventAlerts()
    {
        if(!session.Ready||session.Blocked||eventAlertsBlocked||quitting||latest is null)return;
        try{
            var due=ReminderPlanner.Events(latest.Value,DateTimeOffset.UtcNow,eventSchedule,eventDelivered);if(due.Count==0)return;
            var pending=new HashSet<string>(eventDelivered);foreach(var notice in due)pending.Add(notice.Key);
            ReminderPlanner.Prune(pending,DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());Storage.SaveAlerts(Path.Combine(folder,"event-alerts.json"),pending);eventDelivered.Clear();eventDelivered.UnionWith(pending);
            foreach(var notice in due){Notify(notice.Title,notice.Body);Send(new{type="alert",message=notice.Body});}
            if(latest.Value.GetProperty("settings").TryGetProperty("eventAudio",out var audio)&&audio.GetBoolean())PlaySound("event");
        }catch(Exception error){eventAlertsBlocked=true;Send(new{type="alertError",message="Event reminders paused: "+error.Message});}
    }
    private static string SoundKind(JsonElement message){string kind=message.TryGetProperty("kind",out var value)?value.GetString()??"mob":"mob";if(kind is not ("mob" or "event" or "favorite" or "sighting"))throw new InvalidDataException("Invalid alert type.");return kind;}
    private async Task PlaySightingAfterBeep(double length,long generation){await Task.Delay((int)Math.Max(350,length*1000+80));if(!quitting&&generation==soundGeneration)PlaySound("sighting");}
    private void ChooseSound(string kind)
    {
        var picker = new Microsoft.Win32.OpenFileDialog { Filter = "Notification sounds (*.wav;*.mp3)|*.wav;*.mp3|PCM WAV (*.wav)|*.wav|MP3 (*.mp3)|*.mp3", Title = "Choose notification sound", CheckFileExists = true };
        if (picker.ShowDialog(this) != true) return;
        if (new FileInfo(picker.FileName).Length > 10485760) throw new InvalidDataException("Choose a sound no larger than 10 MB.");
        var extension = Path.GetExtension(picker.FileName).ToLowerInvariant();
        var bytes = File.ReadAllBytes(picker.FileName); NotificationAudio.Validate(bytes, extension);
        var id = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant() + extension;
        var directory = Path.Combine(folder, "Sounds"); Directory.CreateDirectory(directory);
        File.WriteAllBytes(Path.Combine(directory, id), bytes);
        Send(new { type = "soundSelected", kind, id, name = Path.GetFileName(picker.FileName) });
    }
    private void ConfigureOverlay()
    {
        if (latest is null || !session.Ready || session.Blocked) return;
        var settings = latest.Value.GetProperty("settings");
        ConfigureQuestOverlay();
        foreach (bool dps in new[] { false, true })
        {
            string prefix = dps ? "dpsOverlay" : "xpOverlay", xKey = dps ? "dpsOverlayX" : "overlayX", yKey = dps ? "dpsOverlayY" : "overlayY";
            var overlay = dps ? dpsOverlay : xpOverlay;
            try
            {
                if (!settings.TryGetProperty(prefix, out var enabled) || !enabled.GetBoolean()) { overlay?.Hide(); continue; }
                if (overlay is null)
                {
                    overlay = new XpOverlay(() => Send(new { type = "overlayHidden", kind = dps ? "dps" : "xp" }),
                        (x, y) => Send(new { type = "overlayMoved", kind = dps ? "dps" : "xp", x, y }), dps);
                    if (dps) dpsOverlay = overlay; else xpOverlay = overlay;
                    if (settings.TryGetProperty(xKey, out var x) && x.ValueKind == JsonValueKind.Number && settings.TryGetProperty(yKey, out var y) && y.ValueKind == JsonValueKind.Number)
                        overlay.RestorePosition(x.GetDouble(), y.GetDouble());
                }
                overlay.Configure(settings.TryGetProperty(prefix + "Locked", out var locked) && locked.GetBoolean(), settings.TryGetProperty(prefix + "Opacity", out var opacity) ? opacity.GetDouble() : 0.9, settings.TryGetProperty("language", out var language) ? language.GetString() ?? "en" : "en");
                if(dps)overlay.ConfigureDps(CompanionConfig.Group(latest.Value,"dps"),settings.TryGetProperty("dpsOverlayOpacity",out var dpsOpacity)?dpsOpacity.GetDouble():.9);
                if (!overlay.IsVisible) overlay.Show();
                if(dps&&lastDpsBackdropStatus!=overlay.BackdropStatus){lastDpsBackdropStatus=overlay.BackdropStatus;Send(new{type="dpsOverlayStatus",message=overlay.BackdropStatus});}
            }
            catch (Exception error) { overlay?.Hide(); Send(new { type = "operationError", message = (dps ? "DPS" : "XP") + " overlay unavailable: " + error.Message }); }
        }
        return;
    }
    private void ConfigureQuestOverlay()
    {
        if(latest is null)return;
        if(!latest.Value.TryGetProperty("quests",out var quests)){Volatile.Write(ref questReading,0);questOverlay?.Hide();return;}
        Volatile.Write(ref questReading,quests.TryGetProperty("automatic",out var automatic)&&automatic.ValueKind==JsonValueKind.True?1:0);
        if(!quests.TryGetProperty("overlay",out var config)||!config.TryGetProperty("enabled",out var enabled)||enabled.ValueKind!=JsonValueKind.True){questOverlay?.Hide();return;}
        if(questOverlay is null){questOverlay=new QuestOverlay(()=>Send(new{type="questOverlayHidden"}),(x,y)=>Send(new{type="questOverlayMoved",x,y}));if(config.TryGetProperty("x",out var x)&&x.ValueKind==JsonValueKind.Number&&config.TryGetProperty("y",out var y)&&y.ValueKind==JsonValueKind.Number&&x.TryGetDouble(out double px)&&y.TryGetDouble(out double py)&&double.IsFinite(px)&&double.IsFinite(py))questOverlay.RestorePosition(px,py);}
        questOverlay.Configure(config.TryGetProperty("locked",out var locked)&&locked.ValueKind==JsonValueKind.True,config.TryGetProperty("opacity",out var opacity)&&opacity.TryGetDouble(out double alpha)&&double.IsFinite(alpha)?alpha:.9);
        if(!questOverlay.IsVisible)questOverlay.Show();
    }
    private void ConfigureMute()
    {
        bool muted = latest is not null && latest.Value.GetProperty("settings").TryGetProperty("alertsMuted",out var selected) && selected.GetBoolean();
        if (muted && !alertsAreMuted)
        {
            try { sound?.Stop(); compressedSound?.Close(); compressedSound = null; }
            catch (Exception error) { Send(new { type = "operationError", message = "Could not stop notification audio: " + error.Message }); }
        }
        alertsAreMuted = muted;
    }
    private double PlaySound(string kind="mob",bool preview = false)
    {
        if (!preview && latest is not null && latest.Value.GetProperty("settings").TryGetProperty("alertsMuted",out var muted) && muted.GetBoolean()) return 0;
        if(!preview&&latest.HasValue&&CompanionConfig.Quiet(latest.Value,DateTimeOffset.UtcNow))return 0;
        soundGeneration++;
        sound?.Stop(); compressedSound?.Close(); compressedSound = null;
        var settings = latest?.GetProperty("settings");
        JsonElement selected=default;string builtin=kind switch {"event"=>"bell","favorite"=>"beep","sighting"=>"pulse",_=>"chime"};
        if(settings.HasValue&&settings.Value.TryGetProperty("alertSounds",out var sounds)&&sounds.TryGetProperty(kind,out var choice)){choice.TryGetProperty("id",out selected);if(choice.TryGetProperty("builtin",out var built))builtin=built.GetString()??builtin;}
        else if(settings.HasValue)settings.Value.TryGetProperty("customSound",out selected);
        if (selected.ValueKind == JsonValueKind.String)
        {
            var id = selected.GetString()!;
            if (Regex.IsMatch(id, @"\A[a-f0-9]{64}\.(?:wav|mp3)\z"))
            {
                var path = Path.Combine(folder, "Sounds", id);
                try {
                    double seconds=NotificationAudio.Duration(File.ReadAllBytes(path), Path.GetExtension(id));
                    if (id.EndsWith(".mp3", StringComparison.Ordinal))
                    {
                        var player = new MediaPlayer(); compressedSound = player; player.Volume = 0.8;
                        player.MediaFailed += (_, failure) => { if (compressedSound != player) return; player.Close(); compressedSound = null; Send(new { type = "soundError", message = "MP3 playback failed; using the built-in sound. " + failure.ErrorException.Message }); PlayBuiltIn(kind,builtin); };
                        player.MediaOpened += (_, _) => { if (compressedSound != player) return; if (!player.NaturalDuration.HasTimeSpan || player.NaturalDuration.TimeSpan.TotalSeconds > 30.1) { player.Close(); compressedSound = null; Send(new {type="soundError",message="MP3 duration could not be validated; using the built-in sound."}); PlayBuiltIn(kind,builtin); } else player.Play(); };
                        player.MediaEnded += (_, _) => { player.Close(); if (compressedSound == player) compressedSound = null; };
                        player.Open(new Uri(path)); return seconds;
                    }
                    sound?.Dispose(); sound = new System.Media.SoundPlayer(path); sound.Load(); sound.Play(); return seconds;
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or InvalidOperationException)
                { Send(new { type = "soundError", message = "Custom sound unavailable; using the built-in sound. " + error.Message }); }
            }
        }
        PlayBuiltIn(kind,builtin);
        return builtin=="pulse"?.32:.24;
    }
    private void Open() { Show(); if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; Activate(); }
    private void PlayBuiltIn(string kind,string choice) {sound?.Dispose();sound=new System.Media.SoundPlayer(new MemoryStream(AlertTones.Create(choice)));sound.Play();}
    private async Task Quit()
    {
        if (quitting) return;
        quitting = true;
        if (ready) {
            flushId = Guid.NewGuid().ToString("N"); flushing = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Send(new { type = "flushState", requestId = flushId });
            var completed = await Task.WhenAny(flushing.Task, Task.Delay(2000));
            if ((session.Blocked || completed != flushing.Task) && MessageBox.Show(this, "Some changes may be unsaved. Export a backup before quitting. Quit anyway?", "MuTimer", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) {
                quitting = false; Open(); return;
            }
        }
        await StopClient();Close(); Application.Current.Shutdown();
    }
}
