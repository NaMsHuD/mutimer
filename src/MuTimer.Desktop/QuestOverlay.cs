using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace MuTimer;

public sealed class QuestOverlay : Window
{
    readonly Dictionary<string,TextBlock> fields = new();
    readonly ProgressBar progress = new() { Maximum=100,Height=7,Margin=new Thickness(0,8,0,8),Foreground=new SolidColorBrush(Color.FromRgb(174,120,240)) };
    readonly Action hidden;readonly Action<double,double> moved;
    bool disposing,locked;IntPtr handle;
    public QuestOverlay(Action hidden,Action<double,double> moved)
    {
        this.hidden=hidden;this.moved=moved;Title="MuTimer quest overlay";Width=350;SizeToContent=SizeToContent.Height;WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;Background=Brushes.Transparent;Topmost=true;ShowInTaskbar=false;ShowActivated=false;
        Left=SystemParameters.WorkArea.Right-Width-20;Top=SystemParameters.WorkArea.Top+160;
        var content=new StackPanel();Content=new Border{Background=new SolidColorBrush(Color.FromRgb(24,19,33)),BorderBrush=new SolidColorBrush(Color.FromRgb(93,67,120)),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(10),Padding=new Thickness(14),Child=content};
        var header=new DockPanel{Cursor=Cursors.SizeAll};var close=new Button{Content="×",Width=24,Height=24,Foreground=Brushes.White,Background=Brushes.Transparent,BorderThickness=new Thickness(0),ToolTip="Hide quest overlay"};DockPanel.SetDock(close,Dock.Right);header.Children.Add(close);close.Click+=(_,_)=>{Hide();hidden();};Add(header,"title","MuTimer · Quests",14);content.Children.Add(header);
        header.MouseLeftButtonDown+=(_,_)=>{if(!locked&&!close.IsMouseOver){DragMove();moved(Left,Top);}};
        Add(content,"character","",11);Add(content,"target","Choose a quest",17);Add(content,"progress","No counter yet",27);content.Children.Add(progress);Add(content,"location","",11);Add(content,"rate","— kills / minute",14);Add(content,"eta","Waiting for a measured kill rate",12);Add(content,"next","",11);Add(content,"status","Connect the game in Settings",10);
        SourceInitialized+=(_,_)=>{handle=new WindowInteropHelper(this).Handle;ApplyStyle();};Closing+=(_,e)=>{if(!disposing){e.Cancel=true;Hide();hidden();}};
    }
    void Add(Panel panel,string key,string text,int size){var block=new TextBlock{Text=text,FontSize=size,Foreground=size>=14?Brushes.White:new SolidColorBrush(Color.FromRgb(175,163,192)),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,3,0,3)};fields[key]=block;panel.Children.Add(block);}
    public void Update(JsonElement data){foreach(var field in fields)if(data.TryGetProperty(field.Key,out var value)&&value.ValueKind==JsonValueKind.String){string text=value.GetString()!;if(text.Length>500)throw new ArgumentException("Quest overlay text is too long.");field.Value.Text=text;}if(data.TryGetProperty("percent",out var percent)&&percent.TryGetDouble(out double n)&&double.IsFinite(n))progress.Value=Math.Clamp(n,0,100);}
    public void Configure(bool clickThrough,double opacity){locked=clickThrough;Opacity=Math.Clamp(opacity,.5,1);ApplyStyle();}
    void ApplyStyle(){if(handle==IntPtr.Zero)return;long style=GetWindowLongPtr(handle,-20).ToInt64();style=(style|0x08000080)&~0x20L;if(locked)style|=0x20;SetWindowLongPtr(handle,-20,new IntPtr(style));}
    public void RestorePosition(double x,double y){Left=Math.Clamp(x,SystemParameters.VirtualScreenLeft,SystemParameters.VirtualScreenLeft+Math.Max(0,SystemParameters.VirtualScreenWidth-Width));Top=Math.Clamp(y,SystemParameters.VirtualScreenTop,SystemParameters.VirtualScreenTop+Math.Max(0,SystemParameters.VirtualScreenHeight-Math.Max(400,ActualHeight)));}
    public void DisposeOverlay(){disposing=true;Close();}
    [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")]static extern IntPtr GetWindowLongPtr(IntPtr window,int index);
    [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW")]static extern IntPtr SetWindowLongPtr(IntPtr window,int index,IntPtr value);
}
