using System;
using System.ComponentModel;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace MuTimer;

// An isolated public website view. No app bridge, game handles, saved passwords or host objects.
public sealed class LuckyLeaderboardWindow : Window
{
    readonly WebView2 browser=new();readonly Action<object> publish;readonly string directory;
    readonly DispatcherTimer readTimer;bool ready,closing,reading;int attempts;DateTimeOffset next;
    public bool Ready=>ready;
    public LuckyLeaderboardWindow(Window owner,string directory,Action<object> publish)
    {
        Owner=owner;this.directory=directory;this.publish=publish;Title="Lucky of the Day · official ranking";Width=1000;Height=760;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var root=new DockPanel();var note=new TextBlock{Text="Public server1 rankings. If the website asks for a browser check, complete it here. You do not need to sign in. Close this window to keep tracking in the background.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(12)};DockPanel.SetDock(note,Dock.Top);root.Children.Add(note);root.Children.Add(browser);Content=root;
        readTimer=new DispatcherTimer(TimeSpan.FromSeconds(2),DispatcherPriority.Background,async(_,_)=>await Read(),Dispatcher);readTimer.Stop();
        Loaded+=async(_,_)=>{if(!ready)await Initialize();};Closing+=OnClosing;
    }
    static bool Allowed(string url)
    {
        if(!Uri.TryCreate(url,UriKind.Absolute,out var uri)||uri.Scheme!="https"||uri.Host!="bless.gs")return false;
        return uri.AbsolutePath.StartsWith("/cdn-cgi/",StringComparison.Ordinal)||uri.Query.Contains("page=ratings",StringComparison.Ordinal)&&uri.Query.Contains("show=resilienceday",StringComparison.Ordinal)&&System.Text.RegularExpressions.Regex.IsMatch(uri.Query,@"(?:\?|&)serv=server1(?:&|$)");
    }
    async Task Initialize()
    {
        try
        {
            var environment=await CoreWebView2Environment.CreateAsync(userDataFolder:directory);
            await browser.EnsureCoreWebView2Async(environment);var core=browser.CoreWebView2;
            core.Settings.AreHostObjectsAllowed=false;core.Settings.IsWebMessageEnabled=false;core.Settings.IsPasswordAutosaveEnabled=false;core.Settings.IsGeneralAutofillEnabled=false;core.Settings.AreDevToolsEnabled=false;
            core.NavigationStarting+=(_,e)=>{if(!Allowed(e.Uri))e.Cancel=true;};core.NewWindowRequested+=(_,e)=>e.Handled=true;core.DownloadStarting+=(_,e)=>e.Cancel=true;core.PermissionRequested+=(_,e)=>e.State=CoreWebView2PermissionState.Deny;
            core.NavigationCompleted+=(_,_)=>{attempts=0;readTimer.Start();};ready=true;Refresh(true);
        }
        catch(Exception error){publish(new{type="luckyRanking",status="error",error="Ranking source could not open: "+error.Message});}
    }
    public void Refresh(bool force=false)
    {
        if(!ready||DateTimeOffset.UtcNow<next&&!force)return;
        next=DateTimeOffset.UtcNow.AddMinutes(2);publish(new{type="luckyRanking",status="loading"});
        browser.CoreWebView2.Navigate(LuckyLeaderboardFeed.Source);
    }
    async Task Read()
    {
        if(!ready||closing||reading)return;reading=true;
        try
        {
            if(!Allowed(browser.Source?.AbsoluteUri??""))return;
            string encoded=await browser.ExecuteScriptAsync("document.documentElement.outerHTML");
            string html=JsonSerializer.Deserialize<string>(encoded)??"";var rows=LuckyRankingParser.Parse(html);
            publish(new{type="luckyRanking",status="ready",rows,at=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),source=LuckyLeaderboardFeed.Source});readTimer.Stop();
        }
        catch(Exception error){if(++attempts>=10){readTimer.Stop();publish(new{type="luckyRanking",status="error",error="The ranking table is not available yet. Check the source window. "+error.Message});}}
        finally{reading=false;}
    }
    void OnClosing(object? sender,CancelEventArgs e){if(!closing){e.Cancel=true;Hide();}}
    public void DisposeWindow(){closing=true;readTimer.Stop();browser.Dispose();Close();}
}
