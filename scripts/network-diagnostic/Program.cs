using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text.Json;
using MuTimer.NetworkDiagnostic;

if(args.Length==1&&args[0]=="--self-test")
{
    var bytes=new byte[43];bytes[0]=0x45;BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(2),43);bytes[9]=6;
    new byte[]{1,2,3,4}.CopyTo(bytes,12);new byte[]{5,6,7,8}.CopyTo(bytes,16);
    BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(20),1234);BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(22),55901);bytes[32]=0x50;
    var parsed=ReceivePacketParser.Parse(bytes);
    if(parsed is not {SourcePort:1234,DestinationPort:55901,PayloadBytes:3}||parsed.Source.ToString()!="1.2.3.4"||parsed.Destination.ToString()!="5.6.7.8")throw new Exception("IPv4/TCP fixture failed");
    bytes[6]=0x20;if(ReceivePacketParser.Parse(bytes) is not null)throw new Exception("Fragment fixture failed");
    bytes[6]=0;bytes[3]=0;if(ReceivePacketParser.Parse(bytes) is not null)throw new Exception("Malformed length fixture failed");
    if(!ReceivePacketParser.IsInbound(parsed,new IPEndPoint(IPAddress.Parse("5.6.7.8"),55901),new IPEndPoint(IPAddress.Parse("1.2.3.4"),1234))||
        ReceivePacketParser.IsInbound(parsed,new IPEndPoint(IPAddress.Parse("1.2.3.4"),1234),new IPEndPoint(IPAddress.Parse("5.6.7.8"),55901)))
        throw new Exception("Receive direction fixture failed");
    Console.WriteLine("4/4 passive packet parser fixtures passed.");return;
}
if(args.Length!=7||args[0]!="--experimental-receive"||args[1]!="--pid"||args[3]!="--seconds"||args[5]!="--output"||
   !int.TryParse(args[2],out int pid)||pid<=0||!int.TryParse(args[4],out int seconds)||seconds is <1 or >60||!Path.IsPathFullyQualified(args[6]))
{
    Console.Error.WriteLine("Opt-in only: --experimental-receive --pid <Main.exe PID> --seconds <1..60> --output <absolute summary.json>");
    return;
}
if(!OperatingSystem.IsWindows())throw new PlatformNotSupportedException("Live receive capture requires Windows and administrator rights.");
if(File.Exists(args[6])||!Directory.Exists(Path.GetDirectoryName(args[6])))
    throw new IOException("Choose a new summary file in an existing directory; existing files are never overwritten.");
using(var process=System.Diagnostics.Process.GetProcessById(pid))
    if(!process.ProcessName.Equals("Main",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("PID is not Main.exe.");
var endpoints=TcpOwners.ForPid(pid);
if(endpoints.Length==0)throw new InvalidOperationException("Main.exe has no established IPv4/TCP connection; start the game world first.");
var localAddresses=endpoints.Select(e=>e.Local.Address).Distinct().ToArray();
if(localAddresses.Length!=1)throw new InvalidOperationException("Main.exe uses multiple local IPv4 addresses; this bounded diagnostic requires one.");
var totals=new Dictionary<string,(int Count,long Bytes,Dictionary<int,int> Sizes)>();
try
{
using var socket=new Socket(AddressFamily.InterNetwork,SocketType.Raw,ProtocolType.IP);
socket.Bind(new IPEndPoint(localAddresses[0],0));
socket.IOControl(IOControlCode.ReceiveAll,BitConverter.GetBytes(1),new byte[4]);
socket.ReceiveTimeout=1000;
byte[] buffer=new byte[65535];var until=DateTimeOffset.UtcNow.AddSeconds(seconds);int observed=0;
while(DateTimeOffset.UtcNow<until&&observed<100000)
{
    int length;
    try{length=socket.Receive(buffer);}catch(SocketException e)when(e.SocketErrorCode==SocketError.TimedOut){continue;}
    var packet=ReceivePacketParser.Parse(buffer.AsSpan(0,length));
    if(packet is null||packet.PayloadBytes==0)continue;
    // A packet enters the report only if Windows attributes the exact reverse
    // TCP four-tuple to the selected Main.exe PID. Never write payload bytes.
    var endpoint=endpoints.FirstOrDefault(e=>ReceivePacketParser.IsInbound(packet,e.Local,e.Remote));
    if(endpoint is null)continue;
    string key=endpoint.Remote.ToString();
    if(!totals.TryGetValue(key,out var value))value=(0,0,new Dictionary<int,int>());
    value.Sizes[packet.PayloadBytes]=value.Sizes.GetValueOrDefault(packet.PayloadBytes)+1;
    totals[key]=(value.Count+1,value.Bytes+packet.PayloadBytes,value.Sizes);observed++;
}
socket.IOControl(IOControlCode.ReceiveAll,BitConverter.GetBytes(0),new byte[4]);
var summary=new {schema=1,experimental=true,receive_only=true,pid,seconds_requested=seconds,packets=observed,
    endpoints=totals.OrderBy(t=>t.Key).Select(t=>new {remote=t.Key,packets=t.Value.Count,payload_bytes=t.Value.Bytes,
        size_counts=t.Value.Sizes.OrderBy(p=>p.Key).Select(p=>new {bytes=p.Key,count=p.Value}).ToArray()}).ToArray(),
    opcodes=(object?)null,opcode_status="Unavailable: authenticated BLESS-RECORD-V2/legacy inner framing is not decoded by this diagnostic.",
    limits="IPv4 TCP only; no TCP stream reassembly; packet sizes are transport payload sizes, not game message sizes. No payload, tokens, keys or names are saved."};
using(var output=new FileStream(args[6],FileMode.CreateNew,FileAccess.Write,FileShare.None))
    JsonSerializer.Serialize(output,summary,new JsonSerializerOptions{WriteIndented=true});
Console.WriteLine("Wrote receive-only metadata to "+args[6]);
}
catch(SocketException e) when(e.SocketErrorCode==SocketError.AccessDenied)
{
    Console.Error.WriteLine("Windows denied raw-socket capture (10013) before any packets were read. Check that PowerShell is running as Administrator. If it is already elevated, this machine or its security software restricts raw sockets; stop this capture test. MuTimer memory observation can still be tested without it.");
    Environment.ExitCode=2;
}

internal sealed record OwnedEndpoint(IPEndPoint Local,IPEndPoint Remote);
internal static class TcpOwners
{
    private const int Established=5,OwnerPidConnections=4;
    [DllImport("iphlpapi.dll",SetLastError=true)]private static extern uint GetExtendedTcpTable(IntPtr buffer,ref int length,bool order,int family,int tableClass,uint reserved);
    public static OwnedEndpoint[] ForPid(int pid)
    {
        int length=0;_ = GetExtendedTcpTable(IntPtr.Zero,ref length,true,2,OwnerPidConnections,0);
        if(length<4||length>4*1024*1024)throw new InvalidOperationException("Unexpected TCP owner table size.");
        IntPtr ptr=Marshal.AllocHGlobal(length);
        try
        {
            uint result=GetExtendedTcpTable(ptr,ref length,true,2,OwnerPidConnections,0);
            if(result!=0)throw new InvalidOperationException("Windows TCP owner table error "+result);
            byte[] data=new byte[length];Marshal.Copy(ptr,data,0,length);
            uint count=BinaryPrimitives.ReadUInt32LittleEndian(data);
            if(count>100000||(long)4+count*24>length)throw new InvalidOperationException("Invalid TCP owner table.");
            var found=new List<OwnedEndpoint>();
            for(int i=0;i<count;i++)
            {
                var row=data.AsSpan(4+i*24,24);
                if(BinaryPrimitives.ReadInt32LittleEndian(row)!=Established||BinaryPrimitives.ReadInt32LittleEndian(row.Slice(20))!=pid)continue;
                int localPort=BinaryPrimitives.ReadUInt16BigEndian(row.Slice(8,2)),remotePort=BinaryPrimitives.ReadUInt16BigEndian(row.Slice(16,2));
                if(localPort==0||remotePort==0)continue;
                found.Add(new(new IPEndPoint(new IPAddress(row.Slice(4,4)),localPort),new IPEndPoint(new IPAddress(row.Slice(12,4)),remotePort)));
            }
            return found.ToArray();
        }
        finally{Marshal.FreeHGlobal(ptr);}
    }
}
