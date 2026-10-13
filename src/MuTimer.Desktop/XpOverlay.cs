using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Linq;

namespace MuTimer;

public sealed class XpOverlay : Window
{
    private readonly Dictionary<string, TextBlock> values = new();
    private readonly Dictionary<string, TextBlock> captions = new();
    private TextBlock titleBlock = null!; private Button closeButton = null!; private readonly bool isDps;
    private readonly Action hidden;
    private readonly Action<double, double> moved;
    private bool disposing, locked;
    private IntPtr handle;
    private Border frame=null!;
    private StackPanel contentPanel=null!,playerPanel=new();
    private bool backdrop;
    private double scale=1;
    private double desiredOpacity=.9;
    private Brush textBrush=Brushes.White;
    private string backdropStatus="Background blur off.";
    public string BackdropStatus=>backdropStatus;
    private static readonly Brush Muted = new SolidColorBrush(Color.FromRgb(157, 173, 165));
    public XpOverlay(Action hidden, Action<double, double> moved, bool dps = false)
    {
        this.hidden = hidden; this.moved = moved; isDps = dps;
        Title = dps ? "MuTimer DPS overlay" : "MuTimer XP overlay"; Width = 326; SizeToContent = SizeToContent.Height;
        WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; AllowsTransparency = !dps;
        Background = Brushes.Transparent; Topmost = true; ShowInTaskbar = false; ShowActivated = false;
        Left = Math.Max(SystemParameters.VirtualScreenLeft, SystemParameters.WorkArea.Right - Width - 20);
        Top = SystemParameters.WorkArea.Top + (dps ? 285 : 20);
        var border = new Border { Background = new SolidColorBrush(Color.FromArgb(245, 19, 27, 23)), BorderBrush = new SolidColorBrush(Color.FromRgb(76, 100, 84)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(9), Padding = new Thickness(12, 9, 12, 10) };
        var content = new StackPanel(); border.Child = content; Content = border;
        frame=border;contentPanel=content;
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 5), Cursor = Cursors.SizeAll };
        var close = new Button { Content = "×", Width = 24, Height = 23, Background = Brushes.Transparent, Foreground = Muted, BorderThickness = new Thickness(0), ToolTip = "Hide overlay" };
        closeButton = close;
        close.Click += (_, _) => { Hide(); hidden(); }; DockPanel.SetDock(close, Dock.Right); header.Children.Add(close);
        var title = new TextBlock { Text = dps ? "MuTimer · monster DPS" : "MuTimer · XP / hour", Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
        titleBlock = title; header.Children.Add(title);
        header.MouseLeftButtonDown += (_, e) => { if (!locked && !close.IsMouseOver) { DragMove(); moved(Left, Top); } };
        content.Children.Add(header);
        Add(content, "character", "", 11);
        var grid = new Grid { Margin = new Thickness(0, 7, 0, 4) };
        grid.ColumnDefinitions.Add(new ColumnDefinition()); grid.ColumnDefinitions.Add(new ColumnDefinition());
        foreach (var item in dps ? new[] { ("rate", "Recent 30s DPS"), ("projection", "Next hour damage"), ("average", "Session DPS"), ("net", "Observed damage") } : new[] { ("rate", "Recent XP/h"), ("projection", "Next hour"), ("average", "Session XP/h"), ("net", "Net gained") })
        {
            int index = values.Count - 1; if (index % 2 == 0) grid.RowDefinitions.Add(new RowDefinition());
            var cell = new StackPanel { Margin = new Thickness(0, 1, 8, 6) };
            var caption = new TextBlock { Text = item.Item2, Foreground = Muted, FontSize = 10, TextWrapping = TextWrapping.Wrap }; captions[item.Item1] = caption; cell.Children.Add(caption);
            Add(cell, item.Item1, "—", item.Item1 == "rate" ? 22 : 16);
            Grid.SetColumn(cell, index % 2); Grid.SetRow(cell, index / 2); grid.Children.Add(cell);
        }
        content.Children.Add(grid);
        Add(content, "gross", dps ? "No damage samples" : "0 gained · 0 loss", 10);
        Add(content, "next", dps ? "Excellent / critical shares —" : "Next level — · observed 00:00", 10);
        Add(content, "counter", dps ? "Double patterns —" : "Waiting for XP counters", 10);
        Add(content, "status", "Connect the game in Settings", 10);
        if(dps){playerPanel.Margin=new Thickness(0,10,0,0);content.Children.Add(playerPanel);}
        SourceInitialized += (_, _) => { handle = new WindowInteropHelper(this).Handle; ApplyStyle();if(isDps&&HwndSource.FromHwnd(handle)?.CompositionTarget is HwndTarget target)target.BackgroundColor=Colors.Transparent;ApplyBackdrop(); };
        Closing += (_, e) => { if (disposing) return; e.Cancel = true; Hide(); hidden(); };
    }
    private void Add(Panel panel, string key, string text, int size)
    {
        var block = new TextBlock { Text = text, Foreground = size >= 16 ? new SolidColorBrush(Color.FromRgb(172, 215, 189)) : Muted, FontSize = size, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 1, 0, 1) };
        values[key] = block; panel.Children.Add(block);
    }
    public void Update(JsonElement data)
    {
        foreach (var item in values)
            if (data.TryGetProperty(item.Key, out var value) && value.ValueKind == JsonValueKind.String)
            { var text = value.GetString()!; if (text.Length > 200) throw new ArgumentException("Overlay value is too long."); item.Value.Text = text; }
    }
    public void Configure(bool clickThrough, double opacity, string language = "en")
    {
        bool ru = language == "ru";
        titleBlock.Text = isDps ? (ru ? "MuTimer · урон / сек" : "MuTimer · monster DPS") : (ru ? "MuTimer · опыт / час" : "MuTimer · XP / hour");
        closeButton.ToolTip = ru ? "Скрыть оверлей" : "Hide overlay";
        captions["rate"].Text = isDps ? (ru ? "Урон / сек за 30 с" : "Recent 30s DPS") : (ru ? "Опыт / час" : "Recent XP/h");
        captions["projection"].Text = ru ? "Прогноз на час" : isDps ? "Next hour damage" : "Next hour";
        captions["average"].Text = isDps ? (ru ? "Средний урон / сек" : "Session DPS") : (ru ? "Средний опыт / час" : "Session XP/h");
        captions["net"].Text = isDps ? (ru ? "Учтённый урон" : "Observed damage") : (ru ? "Полученный опыт" : "Net gained");
        locked = clickThrough; Opacity = isDps?1:Math.Clamp(opacity, 0.5, 1); ApplyStyle();
    }
    public void ConfigureDps(JsonElement config,double opacity)
    {
        if(!isDps)return;
        scale=CompanionConfig.Number(config,"scale",1,.75,2);contentPanel.LayoutTransform=new ScaleTransform(scale,scale);desiredOpacity=Math.Clamp(opacity,.5,1);
        var background=(Color)ColorConverter.ConvertFromString(CompanionConfig.Color(config,"background","#14121e"));frame.Background=new SolidColorBrush(background);
        frame.BorderBrush=new SolidColorBrush((Color)ColorConverter.ConvertFromString(CompanionConfig.Color(config,"color","#58bbff")));
        textBrush=new SolidColorBrush((Color)ColorConverter.ConvertFromString(CompanionConfig.Color(config,"textColor","#e4e7f2")));
        foreach(var block in values.Values)block.Foreground=textBrush;titleBlock.Foreground=textBrush;
        backdrop=CompanionConfig.Flag(config,"blur");ApplyBackdrop();
        if(handle==IntPtr.Zero)ApplyTransparency(backdrop&&OperatingSystem.IsWindowsVersionAtLeast(10,0,22621));
        Width=Math.Max(326,playerPanel.Tag is double width?width:326)*scale;
        RestorePosition(Left,Top);
    }
    public void UpdatePlayers(JsonElement columns,JsonElement rows)
    {
        if(!isDps||columns.ValueKind!=JsonValueKind.Array||rows.ValueKind!=JsonValueKind.Array||columns.GetArrayLength() is <1 or >6||rows.GetArrayLength()>400)throw new ArgumentException("Invalid player overlay table.");
        var labels=columns.EnumerateArray().Select(c=>c.GetString()??"").ToArray();if(labels.Any(s=>s.Length>40))throw new ArgumentException("Invalid overlay column label.");
        playerPanel.Children.Clear();var header=new TextBlock{Text="Received players · — means unavailable",Foreground=textBrush,FontSize=10,Margin=new Thickness(0,0,0,6)};playerPanel.Children.Add(header);
        var grid=new Grid();double width=0;
        foreach(string label in labels){double w=label=="Nickname"?110:label=="Class"?85:label=="Level"?45:80;width+=w;grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(w)});}
        int row=0;
        void AddRow(string[] text,bool heading){grid.RowDefinitions.Add(new RowDefinition());for(int i=0;i<text.Length;i++){if(text[i].Length>160)throw new ArgumentException("Player overlay field is too long.");var cell=new TextBlock{Text=text[i],Foreground=textBrush,FontSize=heading?10:11,FontWeight=heading?FontWeights.SemiBold:FontWeights.Normal,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(0,2,6,2)};Grid.SetRow(cell,row);Grid.SetColumn(cell,i);grid.Children.Add(cell);}row++;}
        AddRow(labels,true);foreach(var values in rows.EnumerateArray()){if(values.ValueKind!=JsonValueKind.Array||values.GetArrayLength()!=labels.Length)throw new ArgumentException("Player overlay columns do not match.");AddRow(values.EnumerateArray().Select(c=>c.GetString()??"—").ToArray(),false);}
        playerPanel.Children.Add(new ScrollViewer{Content=grid,MaxHeight=360,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});playerPanel.Tag=width+26;Width=Math.Max(326,width+26)*scale;RestorePosition(Left,Top);
    }
    public void ClearPlayers(){playerPanel.Children.Clear();playerPanel.Children.Add(new TextBlock{Text="No current received players",Foreground=textBrush,FontSize=11});}
    private void ApplyBackdrop()
    {
        if(!isDps||handle==IntPtr.Zero)return;
        bool supported=OperatingSystem.IsWindowsVersionAtLeast(10,0,22621);int value=backdrop&&supported?3:1;
        // Uniform window alpha provides real transparency without a backdrop.
        // DWM backdrop requests use a non-layered window and a translucent tint.
        if(backdrop&&supported)Opacity=1;
        var margins=new Margins{Left=backdrop&&supported?-1:0};if(backdrop&&supported)margins.Right=margins.Top=margins.Bottom=-1;
        int glass=DwmExtendFrameIntoClientArea(handle,ref margins),result=supported?DwmSetWindowAttribute(handle,38,ref value,4):-1;
        ApplyTransparency(backdrop&&supported&&result==0&&glass==0);
        backdropStatus=!backdrop?"Background blur off.":supported&&result==0&&glass==0?"Native translucent backdrop requested. Verify blur on your Windows desktop; exclusive fullscreen may hide the overlay.":"Native background blur is unavailable on this Windows version. Using the configured translucent color.";
    }
    private void ApplyTransparency(bool nativeBackdrop)
    {
        Opacity=nativeBackdrop?1:desiredOpacity;
        if(frame.Background is SolidColorBrush brush){var color=brush.Color;color.A=nativeBackdrop?(byte)Math.Round(255*desiredOpacity):(byte)255;frame.Background=new SolidColorBrush(color);}
    }
    public void RestorePosition(double x, double y)
    {
        Left = Math.Clamp(x, SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenLeft + Math.Max(0, SystemParameters.VirtualScreenWidth - Width));
        Top = Math.Clamp(y, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenTop + Math.Max(0, SystemParameters.VirtualScreenHeight - Math.Max(240,ActualHeight)));
    }
    private void ApplyStyle()
    {
        if (handle == IntPtr.Zero) return;
        long style = GetWindowLongPtr(handle, -20).ToInt64();
        style = (style | 0x08000080) & ~0x20L; if (locked) style |= 0x20;
        SetWindowLongPtr(handle, -20, new IntPtr(style));
    }
    public void DisposeOverlay() { disposing = true; Close(); }
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr window, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern IntPtr SetWindowLongPtr(IntPtr window, int index, IntPtr value);
    [StructLayout(LayoutKind.Sequential)]private struct Margins{public int Left,Right,Top,Bottom;}
    [DllImport("dwmapi.dll")]private static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd,ref Margins margins);
    [DllImport("dwmapi.dll")]private static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
}
