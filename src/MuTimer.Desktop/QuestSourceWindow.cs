using System;
using System.ComponentModel;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace MuTimer;

// Public quest encyclopedia only. Isolated browser with no host objects or app message bridge.
public sealed class QuestSourceWindow : Window
{
    public const string Source="https://bless.gs/en/index.php?page=quests";
    readonly WebView2 browser=new();readonly string directory;readonly Action<object> publish;readonly DispatcherTimer timer;
    bool ready,closing,reading;int attempts;
    public QuestSourceWindow(Window owner,string directory,Action<object> publish)
    {
        Owner=owner;this.directory=directory;this.publish=publish;Title="Bless quest encyclopedia";Width=1100;Height=800;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var root=new DockPanel();var note=new TextBlock{Text="Official public quest list. Complete a website browser check here if requested. No login is needed. The table is imported when it finishes loading; the last good catalogue stays available offline.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(12)};DockPanel.SetDock(note,Dock.Top);root.Children.Add(note);root.Children.Add(browser);Content=root;
        timer=new DispatcherTimer(TimeSpan.FromSeconds(2),DispatcherPriority.Background,async(_,_)=>await Read(),Dispatcher);timer.Stop();Loaded+=async(_,_)=>{if(!ready)await Initialize();};Closing+=OnClosing;
    }
    static bool Allowed(string url)=>Uri.TryCreate(url,UriKind.Absolute,out var uri)&&uri.Scheme=="https"&&uri.Host=="bless.gs"&&(uri.AbsolutePath.StartsWith("/cdn-cgi/",StringComparison.Ordinal)||System.Text.RegularExpressions.Regex.IsMatch(uri.Query,@"(?:\?|&)page=quests(?:&|$)"));
    async Task Initialize()
    {
        try{var environment=await CoreWebView2Environment.CreateAsync(userDataFolder:directory);await browser.EnsureCoreWebView2Async(environment);var core=browser.CoreWebView2;core.Settings.AreHostObjectsAllowed=false;core.Settings.IsWebMessageEnabled=false;core.Settings.IsPasswordAutosaveEnabled=false;core.Settings.IsGeneralAutofillEnabled=false;core.Settings.AreDevToolsEnabled=false;core.NavigationStarting+=(_,e)=>{if(!Allowed(e.Uri))e.Cancel=true;};core.NewWindowRequested+=(_,e)=>e.Handled=true;core.DownloadStarting+=(_,e)=>e.Cancel=true;core.PermissionRequested+=(_,e)=>e.State=CoreWebView2PermissionState.Deny;core.NavigationCompleted+=(_,_)=>{attempts=0;timer.Start();};ready=true;Refresh();}
        catch(Exception error){publish(new{type="questCatalogue",status="error",message="Quest source could not open: "+error.Message});}
    }
    public void Refresh(){if(ready){attempts=0;timer.Stop();browser.CoreWebView2.Navigate(Source);}}
    async Task Read()
    {
        if(!ready||closing||reading)return;reading=true;
        try{if(!Allowed(browser.Source?.AbsoluteUri??""))return;string json=await browser.ExecuteScriptAsync("JSON.stringify(window.vm && Array.isArray(window.vm.quests) ? window.vm.quests : [])");string decoded=JsonSerializer.Deserialize<string>(json)??"[]";if(decoded.Length>2000000)throw new InvalidOperationException("Quest catalogue is too large.");using var data=JsonDocument.Parse(decoded);if(data.RootElement.ValueKind!=JsonValueKind.Array||data.RootElement.GetArrayLength() is <1 or >2000)throw new InvalidOperationException("The quest table has not loaded yet.");publish(new{type="questCatalogue",status="ready",rows=data.RootElement.Clone()});timer.Stop();}
        catch(Exception error){if(++attempts>=15){timer.Stop();publish(new{type="questCatalogue",status="error",message="The source did not provide a quest table. The previous catalogue is preserved. "+error.Message});}}
        finally{reading=false;}
    }
    void OnClosing(object? sender,CancelEventArgs e){if(!closing){e.Cancel=true;timer.Stop();Hide();}}
    public void DisposeWindow(){closing=true;timer.Stop();browser.Dispose();Close();}
}
