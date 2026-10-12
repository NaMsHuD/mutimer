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
        RenderOptions.SetBitmapScalingMode(surface,BitmapScalingMode.HighQuality);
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
    public void Update(JsonElement data,string? initialTerrain=null)
    {
        surface.Set(data,initialTerrain);
        bool active=data.GetProperty("active").GetBoolean();var name=data.GetProperty("map_name");string label=name.ValueKind==JsonValueKind.String?name.GetString()!:"Map "+data.GetProperty("map_id").GetInt32();
        if(active&&data.GetProperty("hero").ValueKind==JsonValueKind.Object){var p=data.GetProperty("hero");footer.Text=$"{label} · X {Math.Floor(p.GetProperty("x").GetDouble())}, Y {Math.Floor(p.GetProperty("y").GetDouble())}\n"+(ru?(surface.HasTerrain?"Рельеф из игры · локальные наблюдения":"Рельеф недоступен · только координаты"):(surface.HasTerrain?"Observed terrain · nearby client coverage":"Terrain unavailable · coordinates only"));}else footer.Text=ru?"Войдите в игровой мир · позиция недоступна":"Enter a game world · no current position";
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
    private JsonElement observation;private string? terrainSource,context;private BitmapSource? terrain;private StreamGeometry? edges;
    public bool HasTerrain=>terrain is not null;
    public void Set(JsonElement data,string? initialTerrain=null)
    {
        observation=data.ValueKind==JsonValueKind.Object?data.Clone():default;
        string? nextContext=data.ValueKind==JsonValueKind.Object&&data.GetProperty("active").GetBoolean()?data.GetProperty("session").GetString()+":"+data.GetProperty("map_id").GetInt32():null;
        if(nextContext!=context){context=nextContext;terrainSource=null;terrain=null;edges=null;}
        bool changed=initialTerrain is not null||data.ValueKind!=JsonValueKind.Object||!data.TryGetProperty("terrain_changed",out var change)||change.GetBoolean();
        string? source=initialTerrain??(data.ValueKind==JsonValueKind.Object&&data.GetProperty("terrain").ValueKind==JsonValueKind.String?data.GetProperty("terrain").GetString():null);
        if(changed&&source!=terrainSource){terrainSource=source;terrain=null;edges=null;if(source is not null){
            byte[] flags=Convert.FromBase64String(source);if(flags.Length!=65536)throw new ArgumentException("Invalid map terrain.");var pixels=new byte[65536*4];
            edges=new StreamGeometry();using(var outline=edges.Open()){
                bool Wall(int x,int y)=>x<0||x>255||y<0||y>255||(flags[y*256+x]&12)!=0;
                void Line(int x,int y,int dx,int dy,double x1,double y1,double x2,double y2){if(Wall(x+dx,y+dy)){outline.BeginFigure(new Point(x1,y1),false,false);outline.LineTo(new Point(x2,y2),true,false);}}
                for(int y=0;y<256;y++)for(int x=0;x<256;x++){
                    int i=((255-y)*256+x)*4;byte f=flags[y*256+x];bool wall=(f&12)!=0;pixels[i]=(byte)(wall?40:((f&1)!=0?84:82));pixels[i+1]=(byte)(wall?29:((f&1)!=0?94:74));pixels[i+2]=(byte)(wall?19:((f&1)!=0?53:49));pixels[i+3]=255;
                    if(!wall){int top=255-y;Line(x,y,0,1,x,top,x+1,top);Line(x,y,0,-1,x,top+1,x+1,top+1);Line(x,y,-1,0,x,top,x,top+1);Line(x,y,1,0,x+1,top,x+1,top+1);}
                }
            }edges.Freeze();terrain=BitmapSource.Create(256,256,96,96,PixelFormats.Bgra32,null,pixels,1024);terrain.Freeze();
        }}
        InvalidateVisual();
    }
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);double size=ActualWidth;if(size<=0)return;dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(15,21,28)),null,new Rect(0,0,size,size));
        bool active=observation.ValueKind==JsonValueKind.Object&&observation.GetProperty("active").GetBoolean();var hero=active?observation.GetProperty("hero"):default;
        double span=256.0/Zoom,cx=hero.ValueKind==JsonValueKind.Object?hero.GetProperty("x").GetDouble():128,cy=hero.ValueKind==JsonValueKind.Object?hero.GetProperty("y").GetDouble():128;
        double ox=Zoom==1?0:Math.Clamp(cx-span/2,0,256-span),oy=Zoom==1?0:Math.Clamp(cy-span/2,0,256-span),scale=size/span;
        Point P(double x,double y)=>new((x-ox)*scale,size-(y-oy)*scale);
        dc.PushClip(new RectangleGeometry(new Rect(0,0,size,size),8,8));
        if(terrain is not null)dc.DrawImage(terrain,new Rect(-ox*scale,(oy+span-256)*scale,256*scale,256*scale));
        if(edges is not null){dc.PushTransform(new MatrixTransform(scale,0,0,scale,-ox*scale,(oy+span-256)*scale));dc.DrawGeometry(null,new Pen(new SolidColorBrush(Color.FromArgb(100,151,180,189)),.65/scale),edges);dc.Pop();}
        var grid=new Pen(new SolidColorBrush(Color.FromArgb(26,185,203,213)),.5);for(int k=0;k<=256;k+=16){dc.DrawLine(grid,P(k,oy),P(k,oy+span));dc.DrawLine(grid,P(ox,k),P(ox+span,k));}
        if(active&&ShowMobs)foreach(var mob in observation.GetProperty("monsters").EnumerateArray())dc.DrawEllipse(mob.GetProperty("visible").GetBoolean()?new SolidColorBrush(Color.FromRgb(242,135,109)):Brushes.Gray,new Pen(new SolidColorBrush(Color.FromRgb(11,18,26)),1.2),P(mob.GetProperty("x").GetDouble(),mob.GetProperty("y").GetDouble()),2,2);
        if(active&&ShowLoot)foreach(var drop in observation.GetProperty("drops").EnumerateArray())if(drop.GetProperty("filter").ValueKind==JsonValueKind.String&&drop.TryGetProperty("selected",out var selected)&&selected.GetBoolean()){var p=drop.GetProperty("position");dc.DrawEllipse(Brushes.Gold,null,P(p.GetProperty("x").GetDouble(),p.GetProperty("y").GetDouble()),3,3);}
        if(hero.ValueKind==JsonValueKind.Object){var p=P(cx,cy);dc.DrawEllipse(null,new Pen(Brushes.LightGreen,.8),p,1.5*scale,1.5*scale);dc.DrawEllipse(Brushes.LightGreen,new Pen(Brushes.White,1),p,4,4);}
        var north=new FormattedText("N ↑",System.Globalization.CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),11,Brushes.LightGray,VisualTreeHelper.GetDpi(this).PixelsPerDip);dc.DrawText(north,new Point(size-30,6));
        dc.Pop();
    }
}
