using System;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MuTimer;

public sealed class MapOverlay : Window
{
    private readonly MapSurface surface=new();
    private readonly TextBlock title=new(){Foreground=Brushes.White,FontSize=12,FontWeight=FontWeights.SemiBold};
    private readonly TextBlock footer=new(){Foreground=Brushes.LightGray,FontSize=10,TextWrapping=TextWrapping.Wrap};
    private readonly Action hidden;private readonly Action<double,double> moved;
    private bool disposing,locked,ru;private IntPtr handle;
    public MapOverlay(Action hidden,Action<double,double> moved)
    {
        this.hidden=hidden;this.moved=moved;Title="MuTimer map overlay";WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;Background=Brushes.Transparent;Topmost=true;ShowInTaskbar=false;ShowActivated=false;SizeToContent=SizeToContent.WidthAndHeight;
        Left=SystemParameters.WorkArea.Right-320;Top=SystemParameters.WorkArea.Top+440;
        RenderOptions.SetBitmapScalingMode(surface,BitmapScalingMode.NearestNeighbor);
        var content=new StackPanel();var border=new Border{Background=new SolidColorBrush(Color.FromArgb(245,17,24,33)),BorderBrush=new SolidColorBrush(Color.FromRgb(53,75,70)),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(10),Padding=new Thickness(10),Child=content};Content=border;
        var header=new DockPanel{Margin=new Thickness(0,0,0,8),Cursor=Cursors.SizeAll};var close=new Button{Content="×",Width=24,Background=Brushes.Transparent,Foreground=Brushes.White,BorderThickness=new Thickness(0)};close.Click+=(_,_)=>{Hide();hidden();};DockPanel.SetDock(close,Dock.Right);header.Children.Add(close);header.Children.Add(title);content.Children.Add(header);content.Children.Add(surface);content.Children.Add(footer);
        header.MouseLeftButtonDown+=(_,_)=>{if(!locked&&!close.IsMouseOver){DragMove();moved(Left,Top);}};
        SourceInitialized+=(_,_)=>{handle=new WindowInteropHelper(this).Handle;ApplyStyle();};Closing+=(_,e)=>{if(disposing)return;e.Cancel=true;Hide();hidden();};
        Clear("Connect the game to show the map");
    }
    public void Configure(JsonElement settings,string language)
    {
        ru=language=="ru";
        locked=settings.GetProperty("locked").GetBoolean();Opacity=settings.GetProperty("opacity").GetDouble();int size=settings.GetProperty("size").GetInt32();surface.Width=surface.Height=size;
        surface.Zoom=settings.GetProperty("zoom").GetInt32();surface.ShowMobs=settings.GetProperty("showMobs").GetBoolean();surface.ShowLoot=settings.GetProperty("showLoot").GetBoolean();surface.InvalidateVisual();
        title.Text=language=="ru"?"MuTimer · миникарта":"MuTimer · minimap";ApplyStyle();
        RestorePosition(Left,Top);
    }
    public void Update(JsonElement data)
    {
        surface.Set(data);
        bool active=data.GetProperty("active").GetBoolean();var name=data.GetProperty("map_name");string label=name.ValueKind==JsonValueKind.String?name.GetString()!:"Map "+data.GetProperty("map_id").GetInt32();
        if(active&&data.GetProperty("hero").ValueKind==JsonValueKind.Object){var p=data.GetProperty("hero");footer.Text=$"{label} · X {Math.Floor(p.GetProperty("x").GetDouble())}, Y {Math.Floor(p.GetProperty("y").GetDouble())}\n"+(ru?"Рельеф из игры · локальные наблюдения":"Observed terrain · nearby client coverage");}else footer.Text=ru?"Войдите в игровой мир · позиция недоступна":"Enter a game world · no current position";
    }
    public void Clear(string text){surface.Set(default);footer.Text=text;}
    public void RestorePosition(double x,double y){double size=double.IsFinite(surface.Width)?surface.Width:280;Left=Math.Clamp(x,SystemParameters.VirtualScreenLeft,SystemParameters.VirtualScreenLeft+Math.Max(0,SystemParameters.VirtualScreenWidth-size-22));Top=Math.Clamp(y,SystemParameters.VirtualScreenTop,SystemParameters.VirtualScreenTop+Math.Max(0,SystemParameters.VirtualScreenHeight-size-85));}
    private void ApplyStyle(){if(handle==IntPtr.Zero)return;long style=GetWindowLongPtr(handle,-20).ToInt64();style=(style|0x08000080)&~0x20L;if(locked)style|=0x20;SetWindowLongPtr(handle,-20,new IntPtr(style));}
    public void DisposeOverlay(){disposing=true;Close();}
    [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")]private static extern IntPtr GetWindowLongPtr(IntPtr window,int index);
    [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW")]private static extern IntPtr SetWindowLongPtr(IntPtr window,int index,IntPtr value);
}
public sealed class MapSurface : FrameworkElement
{
    public int Zoom=1;public bool ShowMobs=true,ShowLoot=true;
    private JsonElement observation;private string? terrainSource;private BitmapSource? terrain;
    public void Set(JsonElement data)
    {
        observation=data.ValueKind==JsonValueKind.Object?data.Clone():default;
        string? source=data.ValueKind==JsonValueKind.Object&&data.GetProperty("terrain").ValueKind==JsonValueKind.String?data.GetProperty("terrain").GetString():null;
        if(source!=terrainSource){terrainSource=source;terrain=null;if(source is not null){byte[] flags=Convert.FromBase64String(source);if(flags.Length!=65536)throw new ArgumentException("Invalid map terrain.");var pixels=new byte[65536*4];for(int y=0;y<256;y++)for(int x=0;x<256;x++){int i=((255-y)*256+x)*4;byte f=flags[y*256+x];bool wall=(f&12)!=0;pixels[i]=(byte)(wall?26:((f&1)!=0?67:56));pixels[i+1]=(byte)(wall?24:((f&1)!=0?83:60));pixels[i+2]=(byte)(wall?18:((f&1)!=0?55:43));pixels[i+3]=255;}terrain=BitmapSource.Create(256,256,96,96,PixelFormats.Bgra32,null,pixels,1024);terrain.Freeze();}}
        InvalidateVisual();
    }
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);double size=ActualWidth;if(size<=0)return;dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(15,21,28)),null,new Rect(0,0,size,size));
        bool active=observation.ValueKind==JsonValueKind.Object&&observation.GetProperty("active").GetBoolean();var hero=active?observation.GetProperty("hero"):default;
        double span=256.0/Zoom,cx=hero.ValueKind==JsonValueKind.Object?hero.GetProperty("x").GetDouble():128,cy=hero.ValueKind==JsonValueKind.Object?hero.GetProperty("y").GetDouble():128;
        double ox=Zoom==1?0:Math.Clamp(cx-span/2,0,256-span),oy=Zoom==1?0:Math.Clamp(cy-span/2,0,256-span),scale=size/span;
        Point P(double x,double y)=>new((x-ox)*scale,size-(y-oy)*scale);
        dc.PushClip(new RectangleGeometry(new Rect(0,0,size,size)));
        if(terrain is not null)dc.DrawImage(terrain,new Rect(-ox*scale,(oy+span-256)*scale,256*scale,256*scale));
        var grid=new Pen(new SolidColorBrush(Color.FromArgb(45,145,164,174)),.5);for(int k=0;k<=256;k+=16){dc.DrawLine(grid,P(k,oy),P(k,oy+span));dc.DrawLine(grid,P(ox,k),P(ox+span,k));}
        if(active&&ShowMobs)foreach(var mob in observation.GetProperty("monsters").EnumerateArray())dc.DrawEllipse(mob.GetProperty("visible").GetBoolean()?Brushes.OrangeRed:Brushes.Gray,null,P(mob.GetProperty("x").GetDouble(),mob.GetProperty("y").GetDouble()),2,2);
        if(active&&ShowLoot)foreach(var drop in observation.GetProperty("drops").EnumerateArray())if(drop.GetProperty("filter").ValueKind==JsonValueKind.String){var p=drop.GetProperty("position");dc.DrawEllipse(Brushes.Gold,null,P(p.GetProperty("x").GetDouble(),p.GetProperty("y").GetDouble()),3,3);}
        if(hero.ValueKind==JsonValueKind.Object){var p=P(cx,cy);dc.DrawEllipse(null,new Pen(Brushes.LightGreen,.8),p,1.5*scale,1.5*scale);dc.DrawEllipse(Brushes.LightGreen,new Pen(Brushes.White,1),p,4,4);}
        dc.Pop();
    }
}
