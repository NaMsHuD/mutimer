using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Forms=System.Windows.Forms;

namespace MuTimer;

public static class DesktopWindows
{
    [StructLayout(LayoutKind.Sequential)]private struct Rect{public int Left,Top,Right,Bottom;}
    public static PixelRect Bounds(Window window){GetWindowRect(new WindowInteropHelper(window).Handle,out var r);return new(r.Left,r.Top,r.Right-r.Left,r.Bottom-r.Top);}
    public static Forms.Screen Monitor(string name,Window? window=null)=>Forms.Screen.AllScreens.FirstOrDefault(s=>s.DeviceName==name)??(window is not null?Forms.Screen.FromHandle(new WindowInteropHelper(window).Handle):Forms.Screen.PrimaryScreen!)!;
    public static PixelRect Work(Forms.Screen monitor){var r=monitor.WorkingArea;return new(r.X,r.Y,r.Width,r.Height);}
    public static Forms.Screen At(double x,double y)=>Forms.Screen.FromPoint(new System.Drawing.Point((int)x,(int)y));
    public static double ScreenDpi(Forms.Screen screen){var r=screen.Bounds;IntPtr monitor=MonitorFromPoint(new System.Drawing.Point(r.X+r.Width/2,r.Y+r.Height/2),2);return GetDpiForMonitor(monitor,0,out uint x,out _)==0?x/96.0:1;}
    public static object[] Displays()=>Forms.Screen.AllScreens.Select(s=>new{name=s.DeviceName,label=$"{s.DeviceName} · {s.Bounds.Width} × {s.Bounds.Height}",primary=s.Primary}).Cast<object>().ToArray();
    public static double Dpi(Window window){uint dpi=GetDpiForWindow(new WindowInteropHelper(window).Handle);return dpi==0?1:dpi/96.0;}
    public static void Place(Window window,PixelRect r)=>SetWindowPos(new WindowInteropHelper(window).Handle,IntPtr.Zero,(int)Math.Round(r.X),(int)Math.Round(r.Y),(int)Math.Round(r.Width),(int)Math.Round(r.Height),0x14);
    public static void NonActivating(Window window){var h=new WindowInteropHelper(window).Handle;SetWindowLongPtr(h,-20,new IntPtr(GetWindowLongPtr(h,-20).ToInt64()|0x80|0x08000000));}
    [DllImport("user32.dll")]private static extern bool GetWindowRect(IntPtr h,out Rect rect);
    [DllImport("user32.dll")]private static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int width,int height,uint flags);
    [DllImport("user32.dll")]private static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("user32.dll")]private static extern IntPtr MonitorFromPoint(System.Drawing.Point point,uint flags);
    [DllImport("shcore.dll")]private static extern int GetDpiForMonitor(IntPtr monitor,int type,out uint x,out uint y);
    [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")]private static extern IntPtr GetWindowLongPtr(IntPtr h,int index);
    [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW")]private static extern IntPtr SetWindowLongPtr(IntPtr h,int index,IntPtr value);
}

public sealed class CharacterCompanion : Window
{
    private readonly Window main;
    private readonly WebView2 view=new();
    private readonly Action<object> publish;
    private readonly string folder;
    private readonly DispatcherTimer resized,freshness;
    private long playerAt;
    private JsonElement current=JsonSerializer.SerializeToElement(new{});
    private JsonElement? player;
    private bool loaded,closing,placing,arranging;
    private string? sentModel,sentAssets,gameFolder,gameSignature;
    private long gameGeneration;
    private readonly Dictionary<int,BmdModel> poses=new();private int sentPose=-1;private bool loadingPose;private JsonElement? latestPose;
    public CharacterCompanion(Window main,string folder,Action<object> publish)
    {
        this.main=main;this.folder=folder;this.publish=publish;
        Title="MuTimer character companion";Width=370;Height=690;MinWidth=300;MinHeight=420;MaxWidth=900;MaxHeight=1200;WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.CanResizeWithGrip;ShowInTaskbar=false;ShowActivated=false;Background=new SolidColorBrush(Color.FromRgb(16,16,23));Content=view;
        System.Windows.Shell.WindowChrome.SetWindowChrome(this,new(){CaptionHeight=0,ResizeBorderThickness=new Thickness(6),GlassFrameThickness=new Thickness(0),UseAeroCaptionButtons=false});
        freshness=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};freshness.Tick+=(_,_)=>{if(player.HasValue&&DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()-playerAt>5000){player=null;Send(new{type="characterPlayer",player=(object?)null});}};freshness.Start();
        resized=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(180)};resized.Tick+=(_,_)=>{resized.Stop();if(!placing)ReportPlacement(false);};
        main.LocationChanged+=Follow;main.SizeChanged+=FollowSize;
        SizeChanged+=(_,_)=>{if(loaded&&!placing){resized.Stop();resized.Start();}};
        Closing+=(_,e)=>{if(closing)return;e.Cancel=true;Hide();Send(new{type="characterVisible",enabled=false});publish(new{type="characterWindowChanged",values=new{enabled=false}});};
        IsVisibleChanged+=(_,_)=>Send(new{type="characterVisible",enabled=IsVisible});
        Loaded+=async(_,_)=>{if(view.CoreWebView2 is null)await Initialize();};
    }
    private async Task Initialize()
    {
        try{
            var environment=await CoreWebView2Environment.CreateAsync(userDataFolder:Path.Combine(folder,"WebView2"));await view.EnsureCoreWebView2Async(environment);var core=view.CoreWebView2;
            core.SetVirtualHostNameToFolderMapping("mutimer.local",Path.Combine(AppContext.BaseDirectory,"Web"),CoreWebView2HostResourceAccessKind.DenyCors);
            core.Settings.AreDevToolsEnabled=false;core.Settings.AreDefaultContextMenusEnabled=false;core.Settings.IsPasswordAutosaveEnabled=false;core.Settings.IsGeneralAutofillEnabled=false;
            bool Local(string value)=>Uri.TryCreate(value,UriKind.Absolute,out var uri)&&uri.Scheme=="https"&&uri.Host=="mutimer.local";
            core.NavigationStarting+=(_,e)=>{if(!Local(e.Uri))e.Cancel=true;};core.NewWindowRequested+=(_,e)=>e.Handled=true;core.DownloadStarting+=(_,e)=>e.Cancel=true;core.PermissionRequested+=(_,e)=>e.State=CoreWebView2PermissionState.Deny;
            core.AddWebResourceRequestedFilter("*",CoreWebView2WebResourceContext.All);core.WebResourceRequested+=(_,e)=>{if(!Local(e.Request.Uri)&&!e.Request.Uri.StartsWith("blob:https://mutimer.local/",StringComparison.Ordinal)&&!e.Request.Uri.StartsWith("data:image/jpeg;base64,",StringComparison.Ordinal))e.Response=environment.CreateWebResourceResponse(null,403,"External requests disabled","");};
            core.WebMessageReceived+=(_,e)=>{
                if(!Local(e.Source)||e.WebMessageAsJson.Length>4096)return;
                try{using var doc=JsonDocument.Parse(e.WebMessageAsJson);var m=doc.RootElement;switch(m.GetProperty("type").GetString()){
                    case "characterReady":loaded=true;Configure(current);UpdatePlayer(player);break;
                    case "hideCharacter":Close();break;
                    case "dragCharacter":if(Mouse.LeftButton==MouseButtonState.Pressed){DragMove();ReportPlacement(true);}break;
                    case "chooseCharacterModel":ChooseModel();break;
                    case "chooseCharacterAssets":ChooseAssets();break;
                    case "useGameFiles":Send(new{type="characterUseGameFiles"});publish(new{type="characterWindowChanged",values=new{assetId="",assetName="",modelId="",modelName=""}});gameSignature=null;RefreshGameAssets();break;
                    case "characterAssetsAccepted":publish(new{type="characterAssetsSelected",id=m.GetProperty("id").GetString(),name=m.GetProperty("name").GetString()});break;
                    case "characterModelAccepted":string id=m.GetProperty("id").GetString()!;if(Regex.IsMatch(id,"^[a-f0-9]{64}\\.obj$"))publish(new{type="characterModelSelected",id,name=m.GetProperty("name").GetString()});break;
                    case "characterPreference":string key=m.GetProperty("key").GetString()!;if(key=="lighting"&&m.GetProperty("value").TryGetDouble(out double value)&&value is >=.2 and <=1.5)publish(new{type="characterWindowChanged",values=new{lighting=value}});if(key=="spin"&&m.GetProperty("value").ValueKind is JsonValueKind.True or JsonValueKind.False)publish(new{type="characterWindowChanged",values=new{spin=m.GetProperty("value").GetBoolean()}});break;
                }}catch(Exception error){publish(new{type="operationError",message="Character window: "+error.Message});}
            };
            core.ProcessFailed+=(_,_)=>{Hide();publish(new{type="operationError",message="The character renderer stopped. Quit from the tray and reopen MuTimer; saved models and settings are preserved."});};
            core.Navigate("https://mutimer.local/character.html");
        }catch(Exception error){Hide();publish(new{type="operationError",message="Character viewer unavailable: "+error.Message});}
    }
    public void Configure(JsonElement state)
    {
        current=state.Clone();var c=CompanionConfig.Group(state,"character");
        Topmost=CompanionConfig.Flag(c,"topmost");
        if(!CompanionConfig.Flag(c,"enabled")){Hide();return;}
        placing=true;try{Width=CompanionConfig.Number(c,"width",370,300,900);Height=CompanionConfig.Number(c,"height",690,420,1200);bool opening=!IsVisible;if(opening){Opacity=0;Show();}Reposition();if(opening){double target=Left;bool right=CompanionConfig.Text(c,"side","right")!="left";if(!CompanionConfig.Flag(c,"dock",true)||!SystemParameters.ClientAreaAnimation)Opacity=1;else{BeginAnimation(LeftProperty,new DoubleAnimation{From=target+(right?-Math.Min(Width*.7,230):Math.Min(Width*.7,230)),To=target,Duration=TimeSpan.FromMilliseconds(240),EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});BeginAnimation(OpacityProperty,new DoubleAnimation{From=0,To=1,Duration=TimeSpan.FromMilliseconds(150)});}}}finally{placing=false;}
        if(!loaded)return;
        var settings=state.TryGetProperty("settings",out var s)?s:JsonSerializer.SerializeToElement(new{});
        Send(new{type="characterConfigure",gameFilesAvailable=gameFolder is not null,character=c,settings=new{reducedMotion=CompanionConfig.Flag(settings,"reducedMotion"),language=CompanionConfig.Text(settings,"language","en")},accent=CompanionConfig.Text(settings,"accent","#ae78f0")});
        string assetId=CompanionConfig.Text(c,"assetId");if(assetId!=""&&assetId!=sentAssets)LoadAssets(assetId,CompanionConfig.Text(c,"assetName","Character assets"));
        string id=CompanionConfig.Text(c,"modelId");if(assetId==""&&id!=""&&id!=sentModel)LoadModel(id,CompanionConfig.Text(c,"modelName","Local character asset"));
    }
    public void UpdatePlayer(JsonElement? value){playerAt=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();player=value?.Clone();Send(new{type="characterPlayer",player});RefreshGameAssets();}
    public void RefreshPlacement(){if(IsVisible)Reposition();}
    private void Follow(object? sender,EventArgs e){if(IsVisible&&main.IsVisible&&main.WindowState!=WindowState.Minimized&&CompanionConfig.Flag(CompanionConfig.Group(current,"character"),"dock",true))Reposition();}
    private void FollowSize(object sender,SizeChangedEventArgs e)=>Follow(sender,e);
    private void Reposition()
    {
        if(arranging)return;arranging=true;try{
        var c=CompanionConfig.Group(current,"character");bool dock=CompanionConfig.Flag(c,"dock",true);var monitor=!dock&&CompanionConfig.Position(c,"x") is double x&&CompanionConfig.Position(c,"y") is double y?DesktopWindows.At(x,y):DesktopWindows.Monitor("",main);var work=DesktopWindows.Work(monitor);double dpi=DesktopWindows.ScreenDpi(monitor);
        if(dock&&(!main.IsVisible||main.WindowState==WindowState.Minimized))return;
        PixelRect rect;
        if(dock){var mainRect=DesktopWindows.Bounds(main);var layout=CompanionLayout.Beside(mainRect,Width*dpi,Math.Min(mainRect.Height,work.Height),work,CompanionConfig.Text(c,"side","right"),main.MinWidth*dpi,MinWidth*dpi);if(main.WindowState==WindowState.Normal)DesktopWindows.Place(main,layout.Main);rect=layout.Companion;}
        else rect=CompanionLayout.Clamp(new(CompanionConfig.Position(c,"x")??work.X+20,CompanionConfig.Position(c,"y")??work.Y+20,Width*dpi,Height*dpi),work);
        DesktopWindows.Place(this,rect);
        }finally{arranging=false;}
    }
    private void ReportPlacement(bool manual){if(!loaded||!IsVisible)return;var r=DesktopWindows.Bounds(this);publish(new{type="characterWindowChanged",values=manual?new{x=r.X,y=r.Y,width=ActualWidth,height=ActualHeight,dock=false}:(object)new{width=ActualWidth,height=ActualHeight}});}
    public void SetGameFolder(string? value){if(value==gameFolder)return;gameFolder=value;poses.Clear();sentPose=-1;latestPose=null;gameSignature=null;gameGeneration++;Send(new{type="characterGameAssetsReset",available=value is not null});RefreshGameAssets();}
    private async void RefreshGameAssets()
    {
        if(!loaded||closing||gameFolder is null||!player.HasValue||!player.Value.TryGetProperty("equipment",out var equipment)||equipment.ValueKind!=JsonValueKind.Object)return;
        var observed=player.Value.Clone();bool hasRendered=observed.TryGetProperty("render_model",out var rendered);if(hasRendered&&rendered.ValueKind!=JsonValueKind.Object)return;
        string signature=gameFolder+":"+observed.GetProperty("session").GetString()+":"+observed.GetProperty("class_id").GetInt32()+":"+(hasRendered?rendered.GetProperty("raw_class").ToString()+rendered.GetProperty("parts").GetRawText():"")+JsonSerializer.Serialize(equipment.GetProperty("items").EnumerateArray().Select(i=>new{slot=i.GetProperty("slot"),type=i.GetProperty("type"),name=i.GetProperty("name"),level=i.GetProperty("level"),excellent_flags=i.GetProperty("excellent_flags"),ancient_version=i.GetProperty("ancient_version")}));if(signature==gameSignature)return;gameSignature=signature;long generation=++gameGeneration;string sourceFolder=gameFolder;
        try{var appearance=await Task.Run(()=>GameCharacterAssets.Read(sourceFolder,observed,Path.Combine(AppContext.BaseDirectory,"Web","classic-character-models.json")));if(closing||generation!=gameGeneration)return;Send(new{type="characterGameAssets",appearance,observed});}
        catch(Exception error){if(!closing&&generation==gameGeneration)Send(new{type="characterGameAssets",appearance=new{skeleton=(object?)null,parts=Array.Empty<object>(),missing=new[]{error.Message},source="Installed client data unavailable"}});}
    }
    public async void UpdatePose(JsonElement value)
    {
        if(!loaded||closing||!IsVisible||gameFolder is null||!player.HasValue||value.GetProperty("session").GetString()!=player.Value.GetProperty("session").GetString())return;
        latestPose=value.Clone();int action=value.GetProperty("action").GetInt32();if(action is <0 or >255)return;
        if(!poses.TryGetValue(action,out var model)){
            if(loadingPose)return;loadingPose=true;string source=gameFolder;long generation=gameGeneration;
            try{model=await Task.Run(()=>BmdAssets.Parse(File.ReadAllBytes(Path.Combine(source,"Data","Player","player.bmd")),action));if(closing||source!=gameFolder||generation!=gameGeneration||model.action!=action)return;poses[action]=model;}
            catch(Exception e)when(e is IOException or UnauthorizedAccessException){return;}finally{loadingPose=false;}
        }
        if(latestPose.HasValue&&latestPose.Value.GetProperty("action").GetInt32()==action){Send(new{type="characterPose",pose=latestPose.Value,skeleton=sentPose==action?(BmdModel?)null:model});sentPose=action;}
    }
    private void ChooseAssets()
    {
        var picker=new Microsoft.Win32.OpenFileDialog{Title="Choose authorized exported character assets",Filter="MuTimer GLB asset pack (*.zip)|*.zip",CheckFileExists=true};if(picker.ShowDialog(this)!=true)return;
        if(new FileInfo(picker.FileName).Length>CharacterAssets.MaximumBytes)throw new InvalidDataException("Choose an asset pack no larger than 64 MB.");
        byte[] bytes=File.ReadAllBytes(picker.FileName);_=CharacterAssets.Read(bytes);string id=Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()+".zip";
        string path=Path.Combine(folder,"Models");Directory.CreateDirectory(path);File.WriteAllBytes(Path.Combine(path,id),bytes);LoadAssets(id,Path.GetFileName(picker.FileName));
    }
    private void LoadAssets(string id,string name)
    {
        if(!Regex.IsMatch(id,"^[a-f0-9]{64}\\.zip$"))return;
        try{
            var path=Path.Combine(folder,"Models",id);if(new FileInfo(path).Length>CharacterAssets.MaximumBytes)throw new InvalidDataException("Saved asset pack is too large.");
            byte[] bytes=File.ReadAllBytes(path);if(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()+".zip"!=id)throw new InvalidDataException("Saved assets changed.");
            var pack=CharacterAssets.Read(bytes);Send(new{type="characterAssets",id,name,manifest=pack.Manifest,models=pack.Models});sentAssets=id;
        }catch(Exception error){publish(new{type="operationError",message="Character assets unavailable: "+error.Message});}
    }
    private void ChooseModel()
    {
        var picker=new Microsoft.Win32.OpenFileDialog{Title="Choose an authorized character mesh",Filter="Wavefront OBJ (*.obj)|*.obj",CheckFileExists=true};if(picker.ShowDialog(this)!=true)return;
        if(new FileInfo(picker.FileName).Length>5*1024*1024)throw new InvalidDataException("Choose an OBJ no larger than 5 MB.");
        byte[] bytes=File.ReadAllBytes(picker.FileName);_ = new UTF8Encoding(false,true).GetString(bytes);string id=Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()+".obj";
        string models=Path.Combine(folder,"Models");Directory.CreateDirectory(models);File.WriteAllBytes(Path.Combine(models,id),bytes);LoadModel(id,Path.GetFileName(picker.FileName));
    }
    private void LoadModel(string id,string name)
    {
        if(!Regex.IsMatch(id,"^[a-f0-9]{64}\\.obj$"))return;
        try{var path=Path.Combine(folder,"Models",id);if(new FileInfo(path).Length>5*1024*1024)throw new InvalidDataException("Saved model is too large.");byte[] bytes=File.ReadAllBytes(path);if(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()+".obj"!=id)throw new InvalidDataException("Saved model changed.");Send(new{type="characterMesh",id,name,content=new UTF8Encoding(false,true).GetString(bytes)});sentModel=id;}catch(Exception error){publish(new{type="operationError",message="Character asset unavailable: "+error.Message});}
    }
    private void Send(object value){if(loaded&&view.CoreWebView2 is not null)view.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(value));}
    public void DisposeWindow(){closing=true;gameGeneration++;resized.Stop();freshness.Stop();main.LocationChanged-=Follow;main.SizeChanged-=FollowSize;Close();view.Dispose();}
}

public sealed class DesktopPopupManager : IDisposable
{
    private readonly List<DesktopPopup> windows=new();
    private readonly Action<object> publish;
    private JsonElement state=JsonSerializer.SerializeToElement(new{});
    public DesktopPopupManager(Action<object> publish)=>this.publish=publish;
    public void Configure(JsonElement value){bool changed=!JsonElement.DeepEquals(CompanionConfig.Group(state,"notifications"),CompanionConfig.Group(value,"notifications"))||!JsonElement.DeepEquals(state.TryGetProperty("settings",out var old)?old:JsonSerializer.SerializeToElement(new{}),value.GetProperty("settings"));state=value.Clone();if(changed){foreach(var w in windows.ToArray())w.Configure(state);Reflow();}}
    public void Show(string title,string message,bool preview=false)
    {
        var n=CompanionConfig.Group(state,"notifications");if(!preview&&!CompanionConfig.Flag(n,"enabled",true))return;
        if(!CompanionConfig.Flag(n,"stack",true))foreach(var w in windows.ToArray())w.ForceClose();
        while(windows.Count>=4)windows[0].ForceClose();
        var popup=new DesktopPopup(title,message,preview,state,(x,y,monitor)=>publish(new{type="popupMoved",x,y,monitor}));
        windows.Add(popup);popup.Closed+=(_,_)=>{windows.Remove(popup);Reflow();};popup.Show();Reflow();
    }
    private void Reflow(){for(int i=0;i<windows.Count;i++)windows[i].Place(i);}
    public void RefreshPlacement()=>Reflow();
    public void Dispose(){foreach(var w in windows.ToArray())w.ForceClose();}
}

public sealed class DesktopPopup : Window
{
    private readonly Border surface;
    private readonly DispatcherTimer lifetime;
    private readonly bool preview;
    private readonly Action<double,double,string> moved;
    private readonly int messageLength;private readonly bool detailed,persistent;
    private JsonElement state;
    private bool force,animating;
    public DesktopPopup(string title,string message,bool preview,JsonElement state,Action<double,double,string> moved,bool detailed=false,bool persistent=false)
    {
        this.detailed=detailed;this.persistent=persistent;this.preview=preview;this.state=state.Clone();this.moved=moved;messageLength=message.Length;
        WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;Background=Brushes.Transparent;ShowInTaskbar=false;ShowActivated=false;Topmost=true;Focusable=false;
        surface=new Border{CornerRadius=new CornerRadius(13),BorderThickness=new Thickness(1),Padding=new Thickness(19),Margin=new Thickness(10),RenderTransform=new TranslateTransform()};Content=surface;
        var stack=new StackPanel();surface.Child=stack;var head=new DockPanel{LastChildFill=true};stack.Children.Add(head);
        var close=new Button{Content="×",Background=Brushes.Transparent,Foreground=Brushes.White,BorderThickness=new Thickness(0),Width=25,Focusable=false};DockPanel.SetDock(close,Dock.Right);head.Children.Add(close);close.PreviewMouseLeftButtonDown+=(_,e)=>{e.Handled=true;ForceClose();};
        var heading=new TextBlock{Text=title,Foreground=Brushes.White,FontSize=13,FontWeight=FontWeights.SemiBold};head.Children.Add(heading);
        var text=new TextBlock{Text=message,Foreground=new SolidColorBrush(Color.FromRgb(215,216,231)),FontSize=12,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,12,0,0)};if(detailed)stack.Children.Add(new ScrollViewer{Content=text,MaxHeight=290,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});else stack.Children.Add(text);
        if(preview){head.Cursor=Cursors.SizeAll;head.MouseLeftButtonDown+=(_,e)=>{if(e.OriginalSource==close)return;DragMove();var r=DesktopWindows.Bounds(this);moved(r.X,r.Y,DesktopWindows.Monitor("",this).DeviceName);};}
        else MouseLeftButtonUp+=(_,_)=>Close();
        SourceInitialized+=(_,_)=>DesktopWindows.NonActivating(this);
        lifetime=new DispatcherTimer();lifetime.Tick+=(_,_)=>{lifetime.Stop();Close();};
        Loaded+=(_,_)=>{Configure(state);var n=CompanionConfig.Group(state,"notifications");if(!Reduced()&&CompanionConfig.Text(n,"animation","fade-slide")!="none"){BeginAnimation(OpacityProperty,new DoubleAnimation(0,CompanionConfig.Number(n,"opacity",.94,.4,1),TimeSpan.FromMilliseconds(160)));if(CompanionConfig.Text(n,"animation","fade-slide")=="fade-slide")((TranslateTransform)surface.RenderTransform).BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(12,0,TimeSpan.FromMilliseconds(160)));}if(!persistent)lifetime.Start();};
        Closing+=(_,e)=>{if(force||Reduced()||CompanionConfig.Text(CompanionConfig.Group(this.state,"notifications"),"animation","fade-slide")=="none")return;e.Cancel=true;if(animating)return;animating=true;var fade=new DoubleAnimation(0,TimeSpan.FromMilliseconds(120));fade.Completed+=(_,_)=>ForceClose();BeginAnimation(OpacityProperty,fade);};
        Closed+=(_,_)=>lifetime.Stop();
    }
    private bool Reduced()=>!SystemParameters.ClientAreaAnimation||(state.TryGetProperty("settings",out var s)&&CompanionConfig.Flag(s,"reducedMotion"));
    public void Configure(JsonElement value)
    {
        state=value.Clone();var n=CompanionConfig.Group(state,"notifications");double scale=CompanionConfig.Number(n,"scale",1,.75,1.5);Width=350*scale;Height=(detailed?420:Math.Clamp(106+Math.Ceiling(messageLength/35d)*18,160,340))*scale;surface.LayoutTransform=new ScaleTransform(scale,scale);Opacity=CompanionConfig.Number(n,"opacity",.94,.4,1);
        surface.Background=new SolidColorBrush((Color)ColorConverter.ConvertFromString(CompanionConfig.Color(n,"background","#14121e")));surface.BorderBrush=new SolidColorBrush((Color)ColorConverter.ConvertFromString(CompanionConfig.Color(n,"color","#ae78f0")));
        surface.Effect=CompanionConfig.Flag(n,"glow",true)?new System.Windows.Media.Effects.DropShadowEffect{Color=(Color)ColorConverter.ConvertFromString(CompanionConfig.Color(n,"color","#ae78f0")),BlurRadius=15,ShadowDepth=0,Opacity=.3}:null;
        lifetime.Interval=TimeSpan.FromSeconds(CompanionConfig.Number(n,"displaySeconds",7,2,detailed?60:30));
    }
    public void Place(int index)
    {
        var n=CompanionConfig.Group(state,"notifications");var monitor=DesktopWindows.Monitor(CompanionConfig.Text(n,"monitor","primary"));var work=DesktopWindows.Work(monitor);double dpi=DesktopWindows.ScreenDpi(monitor);
        DesktopWindows.Place(this,CompanionLayout.Popup(work,Width*dpi,Height*dpi,CompanionConfig.Text(n,"preset","bottom-right"),index,CompanionConfig.Position(n,"x"),CompanionConfig.Position(n,"y")));
    }
    public void ForceClose(){force=true;lifetime.Stop();Close();}
}

public sealed class DeathPopupManager : IDisposable
{
    private DesktopPopup? popup;private JsonElement state=JsonSerializer.SerializeToElement(new{});private string? shownId;private readonly Action<object> publish;
    public DeathPopupManager(Action<object> publish)=>this.publish=publish;
    public void Configure(JsonElement value){state=value.Clone();if(popup is not null){var d=CompanionConfig.Group(state,"deaths");if(!d.TryGetProperty("records",out var records)||!records.EnumerateArray().Any(r=>r.GetProperty("id").GetString()==shownId)){Close();return;}popup.Configure(PopupState());popup.Place(0);}}
    private JsonElement PopupState(){var d=CompanionConfig.Group(state,"deaths");return JsonSerializer.SerializeToElement(new{settings=state.TryGetProperty("settings",out var settings)?settings:JsonSerializer.SerializeToElement(new{}),companion=new{notifications=new{preset=CompanionConfig.Position(d,"x").HasValue?"custom":"bottom-right",monitor=CompanionConfig.Position(d,"x") is double x&&CompanionConfig.Position(d,"y") is double y?DesktopWindows.At(x,y).DeviceName:"primary",x=CompanionConfig.Position(d,"x"),y=CompanionConfig.Position(d,"y"),opacity=CompanionConfig.Number(d,"opacity",.94,.4,1),scale=CompanionConfig.Number(d,"scale",1,.75,1.5),displaySeconds=CompanionConfig.Number(d,"duration",12,2,60),animation=CompanionConfig.Text(d,"animation","fade-slide"),color="#58bbff",background="#101722",glow=true}}});}
    public bool Show(string id,bool automatic)
    {
        var d=CompanionConfig.Group(state,"deaths");if(automatic&&(!CompanionConfig.Flag(d,"enabled")||!CompanionConfig.Flag(d,"autoPopup")))return false;
        if(!d.TryGetProperty("records",out var records))return false;var r=records.EnumerateArray().FirstOrDefault(r=>r.GetProperty("id").GetString()==id);if(r.ValueKind!=JsonValueKind.Object)return false;
        string Text(string key)=>r.TryGetProperty(key,out var v)&&v.ValueKind!=JsonValueKind.Null?v.ToString():"Unknown";
        string Class()=>r.TryGetProperty("class_id",out var v)&&v.TryGetInt32(out int c)&&c is >=0 and <=6?new[]{"Dark Wizard","Dark Knight","Fairy Elf","Magic Gladiator","Dark Lord","Summoner","Rage Fighter"}[c]:"Unknown";
        string speed=Text("attack_speed");if(speed=="Unknown"&&Text("estimated_attack_speed")!="Unknown")speed=Text("estimated_attack_speed")+" observed attacks/s (estimated)";else if(speed!="Unknown")speed+=" (verified)";
        string time=DateTimeOffset.FromUnixTimeMilliseconds(r.GetProperty("at").GetInt64()).ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss.fff zzz");
        string damage="Unknown";if(r.TryGetProperty("damage_samples",out var samples)&&samples.ValueKind==JsonValueKind.Array&&samples.GetArrayLength()>0)
            damage=string.Join("\n",samples.EnumerateArray().TakeLast(20).Select(s=>$"{(s.TryGetProperty("direction",out var dir)?dir.ToString():"?")} · {(s.TryGetProperty("kind",out var kind)?kind.ToString():"?")} · {(s.TryGetProperty("amount",out var amount)?amount.ToString():"?")} ({(s.TryGetProperty("evidence",out var evidence)?evidence.ToString():"observed")})"));
        bool confirmed=r.TryGetProperty("confirmed_pvp",out var pvp)&&pvp.ValueKind==JsonValueKind.True;
        string message=$"{time}\nPvP: {(confirmed?(Text("source").StartsWith("User confirmed",StringComparison.Ordinal)?"User confirmed":"Verified"):"Unverified")} · Attacker: {Text("killer")}\nClass: {Class()} · Level: {Text("level")}\nHealth: {Text("hp")} / {Text("max_hp")} · SD: {Text("sd")} / {Text("max_sd")}\nDefense: {Text("defense")}\nFinal damage: {Text("final_damage")} · {Text("damage_type")}\nDamage observations:\n{damage}\nAttack speed: {speed}\nDistance: {Text("distance")} tiles\nSkill: {Text("skill")}\nLocation: {Text("map")} · {Text("x")}, {Text("y")}\nEvidence: {Text("source")}\nTime precision: {Text("timestamp_precision")}";
        Close();shownId=id;popup=new DesktopPopup((confirmed?"PvP death":"Observed death")+" · "+Text("killer"),message,true,PopupState(),(x,y,_)=>publish(new{type="deathPopupMoved",x,y}),detailed:true,persistent:!automatic);popup.Show();popup.Place(0);return true;
    }
    public void Close(){popup?.ForceClose();popup=null;shownId=null;}
    public void Dispose()=>Close();
}
