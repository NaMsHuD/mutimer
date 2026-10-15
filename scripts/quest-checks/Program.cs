using System.ComponentModel;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Win32.SafeHandles;
using MuTimer;

if(args.Length>=2&&args[0]=="--overlay-preview")
{
    Exception? failure=null;var thread=new Thread(()=>{try{
        var overlay=new QuestOverlay(()=>{},(_,_)=>{});overlay.Configure(false,.9);overlay.Update(JsonSerializer.SerializeToElement(new{title="Quest #93",character="Preview character",target="Satyros",progress="665 / 700",percent=95,location="Kanturu",rate="21.2 kills / minute",eta="Estimated remaining · 01:39",next="Next #94: Lord Centurion × 50 · Kalima 2",status="Live · explicit quest counters"}));
        var content=(System.Windows.FrameworkElement)overlay.Content;content.Measure(new System.Windows.Size(350,double.PositiveInfinity));content.Arrange(new System.Windows.Rect(0,0,350,content.DesiredSize.Height));content.UpdateLayout();var image=new System.Windows.Media.Imaging.RenderTargetBitmap(350,(int)Math.Ceiling(content.ActualHeight),96,96,System.Windows.Media.PixelFormats.Pbgra32);image.Render(content);var png=new System.Windows.Media.Imaging.PngBitmapEncoder();png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));using var file=File.Create(args[1]);png.Save(file);overlay.DisposeOverlay();
    }catch(Exception e){failure=e;}});thread.SetApartmentState(ApartmentState.STA);thread.Start();thread.Join();if(failure is not null)throw failure;Console.WriteLine("Native quest overlay preview rendered.");return;
}
if(args.Length>=2&&args[0]=="--observer")
{
    using var cancellation=new CancellationTokenSource(TimeSpan.FromSeconds(args.Length>2?int.Parse(args[2]):30));
    using var client=new BlessProcessClient(value=>{var data=JsonSerializer.SerializeToElement(value);string? type=data.GetProperty("type").GetString();if(type is "questProgress" or "questObserverStatus")Console.WriteLine(data.GetRawText());},rememberInstallation:false,questEnabled:()=>true);
    try{await client.RunAsync(int.Parse(args[1]),cancellation.Token);}catch(OperationCanceledException)when(cancellation.IsCancellationRequested){}
    return;
}
if(args.Length>0){await Live(args);return;}
int passed=0;
void Check(bool condition,string name){if(!condition)throw new Exception(name);passed++;}
Check(QuestProgressParser.Parse("[Quest] Killed Satyross [389/700]")==new QuestProgressFact("main","Satyross",389,700),"actual screenshot");
Check(QuestProgressParser.Parse("[RQuest] Killed Spider [2/10]")?.Kind=="random","random distinguished");
foreach(string text in new[]{"Name: [Quest] Killed Satyross [389/700]","[Quest] Killed Satyross [701/700]","[Quest] Killed Satyross [0/0]","[Quest] Killed Satyross [1/1000001]","[Quest] Killed Satyross [1/7]\n", "[Quest] Killed Satyross [1/7] suffix"})Check(QuestProgressParser.Parse(text)==null,"reject invalid text: "+text);
var memory=new Dictionary<uint,byte[]>();byte[] Bytes(int size,params(uint offset,uint value)[] words){var b=new byte[size];foreach(var(o,v)in words)BitConverter.GetBytes(v).CopyTo(b,(int)o);return b;}
uint chat=0x100000,vector=0x200000,record=0x300000,textAddress=0x400000;
memory[QuestMessageObserver.ChatPointer]=Bytes(4,(0,chat));memory[chat+0x40]=Bytes(12,(0,vector),(4,vector+4),(8,vector+8));memory[chat+0x58]=new byte[12];memory[vector]=Bytes(4,(0,record));
void Message(string text,uint type=6,uint senderLength=0){var b=Encoding.UTF8.GetBytes(text);memory[textAddress]=b;memory[record]=Bytes(0x38,(0x10,senderLength),(0x14,15),(0x18,textAddress),(0x28,(uint)b.Length),(0x2c,255),(0x30,type));}
byte[] Read(uint a,int size){if(!memory.TryGetValue(a,out var b)||b.Length<size)throw new InvalidDataException("Bad fixture read");return b.AsSpan(0,size).ToArray();}
var observer=new QuestMessageObserver();Message("[Quest] Killed Satyross [388/700]");Check(observer.Observe("Alice",Read).Count==0,"prime skips history");Message("[Quest] Killed Satyross [389/700]");Check(observer.Observe("Alice",Read).Single().Completed==389,"new system message");Check(observer.Observe("Alice",Read).Count==0,"duplicate skipped");Message("[Quest] Killed Satyross [390/700]");Check(observer.Observe("Bob",Read).Count==0,"character switch primes");Message("[Quest] Killed Satyross [391/700]",senderLength:4);Check(observer.Observe("Bob",Read).Count==0,"named sender excluded");Message("[Quest] Killed Satyross [392/700]",type:1);Check(observer.Observe("Bob",Read).Count==0,"ordinary chat excluded");
Message("[Quest] Killed Satyross [393/700]");int reads=0;byte[] Unstable(uint a,int size){var b=Read(a,size);if(a==record&&++reads==2)b[0x34]=1;return b;}Check(observer.Observe("Bob",Unstable).Count==0,"changing records excluded");
@record=0xaa712360;textAddress=0xa9e7f9c0;memory[vector]=Bytes(4,(0,record));Message("[Quest] Killed Satyross [394/700]");Check(observer.Observe("Bob",Read).Single().Completed==394,"LARGEADDRESSAWARE record and string above 2 GB");
memory[chat+0x40]=new byte[12];memory[chat+0x58]=Bytes(12,(0,vector),(4,vector+4),(8,vector+8));Message("[Quest] Killed Satyross [395/700]",type:3);Check(observer.Observe("Bob",Read).Single().Completed==395,"blue per-kill system notices");
memory[chat+0x40]=Bytes(12,(0,vector),(4,vector+804),(8,vector+804));try{observer.Observe("Bob",Read);throw new Exception("accepted oversized vector");}catch(InvalidDataException){passed++;}
Console.WriteLine($"Passed {passed} native quest checks.");

static async Task Live(string[] args)
{
    foreach(var process in Process.GetProcessesByName("Main"))
    {
        try
        {
            using(process)
            {
                string file=process.MainModule?.FileName??"";
                if(!File.Exists(file)||Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))).ToLowerInvariant()!=BlessClientProfile.OctoberUpdate.Sha256)continue;
                using var handle=Native.OpenProcess(0x1010,false,process.Id);if(handle.IsInvalid)continue;
                byte[] Read(uint address,int count){if(count==0)return Array.Empty<byte>();var b=new byte[count];if(!Native.ReadProcessMemory(handle,new IntPtr(address),b,count,out var received)||received.ToInt64()!=count)throw new Win32Exception(Marshal.GetLastWin32Error());return b;}
                uint hero=BitConverter.ToUInt32(Read(BlessClientProfile.HeroPointer,4));if(!BlessMapNames.ValidPointer(hero))continue;var a=Read(hero+0x4a,32);if(!a.SequenceEqual(Read(hero+0x4a,32)))continue;int end=Array.IndexOf(a,(byte)0);if(end<1)continue;string name=Encoding.UTF8.GetString(a,0,end);
                Console.WriteLine(JsonSerializer.Serialize(new{pid=process.Id,character=name,quest_reader="read-only",chat_pointer=BitConverter.ToUInt32(Read(QuestMessageObserver.ChatPointer,4)).ToString("X8")}));
                if(args[0]!="--observe"||args.Length<2||!int.TryParse(args[1],out int target)||target!=process.Id)continue;
                int seconds=args.Length>2?Math.Clamp(int.Parse(args[2]),1,120):30;var reader=new QuestMessageObserver();var start=Stopwatch.StartNew();int messages=0,errors=0;
                while(start.Elapsed.TotalSeconds<seconds&&!process.HasExited)
                {
                    try{if(hero!=BitConverter.ToUInt32(Read(BlessClientProfile.HeroPointer,4))||!a.SequenceEqual(Read(hero+0x4a,32)))break;foreach(var fact in reader.Observe(name,Read)){messages++;Console.WriteLine(JsonSerializer.Serialize(new{at=DateTimeOffset.UtcNow,fact}));}if(start.Elapsed.TotalSeconds<1)Console.WriteLine(JsonSerializer.Serialize(new{initial_records=reader.LastRecordCount,quest_messages=reader.LastSnapshot.TakeLast(5)}));}
                    catch(Exception e)when(e is Win32Exception or InvalidDataException){errors++;reader.Reset();if(errors<=3)Console.WriteLine(JsonSerializer.Serialize(new{error=e.Message}));}
                    await Task.Delay(1000);
                }
                Console.WriteLine(JsonSerializer.Serialize(new{seconds=start.Elapsed.TotalSeconds,messages,errors}));
            }
        }
        catch(Exception e)when(e is Win32Exception or IOException or InvalidOperationException){Console.WriteLine(JsonSerializer.Serialize(new{error=e.Message}));}
    }
}
static class Native
{
    [DllImport("kernel32.dll",SetLastError=true)]internal static extern SafeProcessHandle OpenProcess(uint access,bool inherit,int pid);
    [DllImport("kernel32.dll",SetLastError=true)]internal static extern bool ReadProcessMemory(SafeProcessHandle process,IntPtr address,[Out]byte[] buffer,int count,out IntPtr read);
}
