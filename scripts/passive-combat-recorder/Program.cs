using System.IO;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using MuTimer;

if(args.Length!=3||!int.TryParse(args[0],out int pid)||!int.TryParse(args[1],out int seconds)||seconds<1||seconds>300)
    throw new ArgumentException("Usage: PID SECONDS(1..300) NEW_OUTPUT_DIRECTORY");
string output=Path.GetFullPath(args[2]);
if(Directory.Exists(output))throw new IOException("Output already exists.");
using var process=Process.GetProcessById(pid);
string executable=process.MainModule?.FileName??throw new IOException("No game image.");
using(var image=File.OpenRead(executable))
    if(!Convert.ToHexString(SHA256.HashData(image)).Equals(BlessPacketDecoder.Hash,StringComparison.OrdinalIgnoreCase))
        throw new InvalidDataException("Not the verified October 13 build.");
var peers=GameTcpPeer.ForProcess(pid);
if(peers.Length!=1)throw new InvalidDataException("Exactly one established game connection is required.");
var peer=peers[0];
using var capture=new NativePacketCapture(peer);
Directory.CreateDirectory(output);
var started=DateTimeOffset.UtcNow;
File.WriteAllText(Path.Combine(output,"session.json"),JsonSerializer.Serialize(new{pid,executable,peer,seconds,started,method="Passive Npcap receive + read-only client observer; no debugger",sha256=BlessPacketDecoder.Hash}));
using var observations=new StreamWriter(Path.Combine(output,"observations.jsonl")){AutoFlush=true};
using var frames=new StreamWriter(Path.Combine(output,"frames.jsonl")){AutoFlush=true};
using var deaths=new StreamWriter(Path.Combine(output,"deaths.jsonl")){AutoFlush=true};
var gate=new object();var tracker=new PacketKillTracker();var stream=new PacketStream();
var opcodes=new SortedDictionary<string,long>();long observationCount=0,deathCount=0;
string? failure=null,observerFailure=null;uint drops=0,interfaceDrops=0;
using var cancellation=new CancellationTokenSource();
void Publish(object value){lock(gate){observations.WriteLine(JsonSerializer.Serialize(new{utc=DateTimeOffset.UtcNow,body=value}));observationCount++;}}
using var client=new BlessProcessClient(Publish,diagnosticPublish:Publish,rememberInstallation:false,packetContext:context=>{lock(gate)tracker.Context(context);});
var observer=Task.Run(async()=>{try{await client.RunAsync(pid,cancellation.Token);}catch(OperationCanceledException)when(cancellation.IsCancellationRequested){}catch(Exception e){lock(gate)observerFailure=e.ToString();}});
Console.CancelKeyPress+=(_,e)=>{e.Cancel=true;cancellation.Cancel();};
var clock=Stopwatch.StartNew();long checkedAt=-1000;
Console.WriteLine($"READY: {seconds}s passive recording of PID {pid}; {output}");
object Summary(bool complete){lock(gate)return new{started,ended=DateTimeOffset.UtcNow,elapsed_seconds=clock.Elapsed.TotalSeconds,requested_seconds=seconds,complete,error=failure,observer_error=observerFailure,frames=stream.Frames,encrypted=stream.Encrypted,opcodes,driver_drops=drops,interface_drops=interfaceDrops,counter_gaps=stream.CounterGaps,duplicate_bytes=stream.Duplicates,initial_bytes_skipped=stream.SkippedBytes,observations=observationCount,deaths=deathCount,scope="Only this game's received TCP stream and read-only memory observations; no server-internal telemetry"};}
try
{
    while(clock.Elapsed.TotalSeconds<seconds&&!cancellation.IsCancellationRequested)
    {
        if(File.Exists(Path.Combine(output,"stop.request")))break;
        var packet=capture.Read(out long at);
        if(packet is not null&&InboundTcpPacket.Read(packet,capture.LinkType,peer,out uint sequence,out var payload))
            foreach(var frame in stream.Add(sequence,payload,at))
            {
                string opcode=frame[frame[0]==0xc1?2:3].ToString("X2");opcodes[opcode]=opcodes.GetValueOrDefault(opcode)+1;
                frames.WriteLine(JsonSerializer.Serialize(new{at,opcode,hex=Convert.ToHexString(frame)}));
                lock(gate){var death=tracker.Observe(frame,at);if(death is not null){deaths.WriteLine(JsonSerializer.Serialize(death));deathCount++;}}
            }
        if(clock.ElapsedMilliseconds-checkedAt>=1000)
        {
            checkedAt=clock.ElapsedMilliseconds;stream.CheckGap(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            (drops,interfaceDrops)=capture.Drops();
            if(drops!=0||interfaceDrops!=0)throw new InvalidDataException("Capture loss; stopped to preserve evidence integrity.");
            if(!GameTcpPeer.ForProcess(pid).Contains(peer))throw new IOException("Game connection changed or closed; stopped.");
            lock(gate)if(observerFailure is not null)throw new IOException("Read-only observer failed: "+observerFailure);
            File.WriteAllText(Path.Combine(output,"progress.json"),JsonSerializer.Serialize(Summary(false)));
        }
        if(packet is null)await Task.Delay(5);
    }
}
catch(Exception e){failure=e.ToString();}
finally
{
    try{(drops,interfaceDrops)=capture.Drops();}catch(Exception e){failure??=e.ToString();}
    cancellation.Cancel();await observer;
    var summary=JsonSerializer.Serialize(Summary(failure is null&&observerFailure is null&&clock.Elapsed.TotalSeconds>=seconds),new JsonSerializerOptions{WriteIndented=true});
    File.WriteAllText(Path.Combine(output,"summary.json"),summary);Console.WriteLine(summary);
}
return failure is null&&observerFailure is null?0:1;
