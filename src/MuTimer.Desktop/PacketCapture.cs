using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace MuTimer;

public sealed record GameTcpPeer(string Local,int LocalPort,string Remote,int RemotePort)
{
    public string Filter=>$"tcp and src host {Remote} and src port {RemotePort} and dst host {Local} and dst port {LocalPort}";
    public static GameTcpPeer[] ForProcess(int pid)
    {
        int size=0;uint error=GetExtendedTcpTable(0,ref size,false,2,5,0);if(error!=122&&error!=0)throw new Win32Exception((int)error);
        nint memory=Marshal.AllocHGlobal(size);
        try
        {
            error=GetExtendedTcpTable(memory,ref size,false,2,5,0);if(error!=0)throw new Win32Exception((int)error);
            int count=Marshal.ReadInt32(memory);if(count<0||4L+24L*count>size)throw new InvalidDataException("Invalid Windows connection table.");
            var result=new List<GameTcpPeer>();
            for(int i=0;i<count;i++)
            {
                nint row=memory+4+24*i;if(Marshal.ReadInt32(row)!=5||Marshal.ReadInt32(row,20)!=pid)continue;
                string Address(int offset)=>new IPAddress(unchecked((uint)Marshal.ReadInt32(row,offset))).ToString();
                int Port(int offset)=>((Marshal.ReadByte(row,offset)<<8)|Marshal.ReadByte(row,offset+1));
                result.Add(new(Address(4),Port(8),Address(12),Port(16)));
            }
            return result.Distinct().ToArray();
        }
        finally{Marshal.FreeHGlobal(memory);}
    }
    [DllImport("iphlpapi.dll")]static extern uint GetExtendedTcpTable(nint table,ref int size,[MarshalAs(UnmanagedType.Bool)]bool order,int family,int tableClass,uint reserved);
}

public static class InboundTcpPacket
{
    public static bool Read(ReadOnlySpan<byte> packet,int link,GameTcpPeer peer,out uint sequence,out byte[] payload)
    {
        sequence=0;payload=Array.Empty<byte>();int offset;
        if(link==1)
        {
            if(packet.Length<14)return false;offset=14;int type=BinaryPrimitives.ReadUInt16BigEndian(packet.Slice(12,2));
            for(int i=0;i<2&&type is 0x8100 or 0x88a8;i++){if(packet.Length<offset+4)return false;type=BinaryPrimitives.ReadUInt16BigEndian(packet.Slice(offset+2,2));offset+=4;}
            if(type!=0x800)return false;
        }
        else if(link==0){if(packet.Length<4||BinaryPrimitives.ReadInt32LittleEndian(packet[..4])!=2)return false;offset=4;}
        else if(link is 12 or 101)offset=0;else throw new InvalidDataException("This network adapter's packet format is not supported.");
        if(packet.Length<offset+20||packet[offset]>>4!=4||packet[offset+9]!=6)return false;
        int ihl=(packet[offset]&15)*4,total=BinaryPrimitives.ReadUInt16BigEndian(packet.Slice(offset+2,2));
        if(!packet.Slice(offset+12,4).SequenceEqual(IPAddress.Parse(peer.Remote).GetAddressBytes())||!packet.Slice(offset+16,4).SequenceEqual(IPAddress.Parse(peer.Local).GetAddressBytes()))return false;
        if(ihl<20||total<ihl+20||packet.Length<offset+total)throw new InvalidDataException("Truncated game IP packet.");
        if((BinaryPrimitives.ReadUInt16BigEndian(packet.Slice(offset+6,2))&0x3fff)!=0)throw new InvalidDataException("Fragmented game IP packets are unsupported; tracking paused.");
        int tcp=offset+ihl;if(BinaryPrimitives.ReadUInt16BigEndian(packet.Slice(tcp,2))!=peer.RemotePort||BinaryPrimitives.ReadUInt16BigEndian(packet.Slice(tcp+2,2))!=peer.LocalPort)return false;
        int header=(packet[tcp+12]>>4)*4;if(header<20||ihl+header>total)throw new InvalidDataException("Invalid game TCP header.");
        sequence=BinaryPrimitives.ReadUInt32BigEndian(packet.Slice(tcp+4,4));if((packet[tcp+13]&2)!=0)sequence++;
        payload=packet.Slice(tcp+header,total-ihl-header).ToArray();return payload.Length>0;
    }
}

// Direct Npcap API. No send API is imported and no external capture process is launched.
public sealed class NativePacketCapture:IDisposable
{
    [StructLayout(LayoutKind.Sequential)]struct Bpf{public uint Length;public nint Instructions;}
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate nint Open([MarshalAs(UnmanagedType.LPStr)]string name,int snap,int promiscuous,int timeout,StringBuilder error);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate nint OpenOffline([MarshalAs(UnmanagedType.LPStr)]string name,StringBuilder error);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate int Next(nint capture,out nint header,out nint data);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate void Close(nint capture);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate int Link(nint capture);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate int NonBlock(nint capture,int nonblock,StringBuilder error);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate int Compile(nint capture,out Bpf program,[MarshalAs(UnmanagedType.LPStr)]string filter,int optimize,uint mask);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate int SetFilter(nint capture,ref Bpf program);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate void FreeCode(ref Bpf program);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate nint Error(nint capture);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate int Stats(nint capture,nint stats);
    static readonly Lazy<nint> Library=new(()=>{
        string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),"Npcap","wpcap.dll");
        if(!File.Exists(path))throw new IOException("Install the Npcap capture driver to read game packets. Wireshark does not need to run.");
        nint module=LoadLibraryEx(path,0,0x1100);if(module==0)throw new Win32Exception(Marshal.GetLastWin32Error(),"Npcap could not be loaded.");return module;
    });
    static T Function<T>(string name)where T:Delegate=>Marshal.GetDelegateForFunctionPointer<T>(NativeLibrary.GetExport(Library.Value,name));
    readonly Next next=Function<Next>("pcap_next_ex");readonly Close close=Function<Close>("pcap_close");readonly Error error=Function<Error>("pcap_geterr");readonly Stats stats=Function<Stats>("pcap_stats");
    nint handle;public int LinkType{get;}
    public NativePacketCapture(string savefile)
    {
        var message=new StringBuilder(256);handle=Function<OpenOffline>("pcap_open_offline")(savefile,message);
        if(handle==0)throw new IOException(message.ToString());LinkType=Function<Link>("pcap_datalink")(handle);
    }
    public NativePacketCapture(GameTcpPeer peer)
    {
        var adapter=NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(n=>n.GetIPProperties().UnicastAddresses.Any(a=>a.Address.ToString()==peer.Local))??throw new IOException("The game's network adapter is unavailable.");
        string device="\\Device\\NPF_"+(adapter.Id.StartsWith("{",StringComparison.Ordinal)?adapter.Id:"{"+adapter.Id+"}");
        var message=new StringBuilder(256);handle=Function<Open>("pcap_open_live")(device,262144,0,100,message);
        if(handle==0)throw new IOException("Packet capture unavailable: "+message+" Check Npcap's capture permissions.");
        try
        {
            if(Function<NonBlock>("pcap_setnonblock")(handle,1,message)!=0)throw new IOException(message.ToString());
            LinkType=Function<Link>("pcap_datalink")(handle);if(LinkType is not (0 or 1 or 12 or 101))throw new IOException("Unsupported network adapter format.");
            if(Function<Compile>("pcap_compile")(handle,out var program,peer.Filter,1,0xffffffff)!=0)throw new IOException(GetError());
            try{if(Function<SetFilter>("pcap_setfilter")(handle,ref program)!=0)throw new IOException(GetError());}finally{Function<FreeCode>("pcap_freecode")(ref program);}
        }
        catch{Dispose();throw;}
    }
    string GetError()=>Marshal.PtrToStringAnsi(error(handle))??"Capture error";
    public byte[]? Read(out long at)
    {
        at=0;int result=next(handle,out var header,out var data);if(result==0)return null;if(result==-2)throw new EndOfStreamException();if(result<0)throw new IOException(GetError());
        int length=Marshal.ReadInt32(header,8),original=Marshal.ReadInt32(header,12);
        if(length<0||length>262144||length!=original)throw new InvalidDataException("Truncated captured game packet.");
        at=(long)Marshal.ReadInt32(header)*1000+Marshal.ReadInt32(header,4)/1000;
        byte[] packet=new byte[length];Marshal.Copy(data,packet,0,length);return packet;
    }
    public (uint Dropped,uint InterfaceDropped) Drops()
    {
        nint memory=Marshal.AllocHGlobal(64);try{for(int i=0;i<64;i++)Marshal.WriteByte(memory,i,0);if(stats(handle,memory)!=0)throw new IOException(GetError());return(unchecked((uint)Marshal.ReadInt32(memory,4)),unchecked((uint)Marshal.ReadInt32(memory,8)));}finally{Marshal.FreeHGlobal(memory);}
    }
    public void Dispose(){if(handle!=0){close(handle);handle=0;}}
    [DllImport("kernel32.dll",EntryPoint="LoadLibraryExW",CharSet=CharSet.Unicode,SetLastError=true)]static extern nint LoadLibraryEx(string file,nint reserved,uint flags);
}

public sealed class PacketReceiveFeed:IDisposable
{
    readonly Action<object> publish;readonly object gate=new();readonly PacketKillTracker tracker=new();
    CancellationTokenSource? cancellation;Task? task;int pid;string? path;long generation;
    public PacketReceiveFeed(Action<object> publish){this.publish=publish;}
    public bool IsCurrent(PacketDeath value){lock(gate)return tracker.IsCurrent(value);}
    public void Context(PacketWorldContext value){lock(gate)tracker.Context(value);}
    public void Configure(int target,string? executable,bool enabled)
    {
        if(enabled&&pid==target&&path==executable&&cancellation is not null)return;
        var previous=cancellation;previous?.Cancel();if(previous is not null){if(task is not null)_=task.ContinueWith(_=>previous.Dispose());else previous.Dispose();}cancellation=null;
        pid=0;path=null;lock(gate)tracker.Reset();long current=Interlocked.Increment(ref generation);
        if(!enabled||target<=0||executable is null){publish(new{type="packetFeedStatus",status="off",message="Packet tracking is off."});return;}
        pid=target;path=executable;var stop=new CancellationTokenSource();cancellation=stop;
        task=Task.Run(async()=>{
            void Status(string state,string message,PacketStream? stream=null,uint drops=0,uint interfaceDrops=0){if(current==Interlocked.Read(ref generation)&&!stop.IsCancellationRequested)publish(new{type="packetFeedStatus",status=state,message,frames=stream?.Frames??0,encrypted=stream?.Encrypted??0,duplicate_bytes=stream?.Duplicates??0,sync_skipped_bytes=stream?.SkippedBytes??0,counter_gaps=stream?.CounterGaps??0,driver_drops=drops,interface_drops=interfaceDrops});}
            PacketStream? currentStream=null;
            try
            {
                using(var input=File.OpenRead(executable))if(!Convert.ToHexString(SHA256.HashData(input)).Equals(BlessPacketDecoder.Hash,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Packet decoding requires the verified October 13 client build.");
                while(!stop.IsCancellationRequested)
                {
                    var peers=GameTcpPeer.ForProcess(target);if(peers.Length!=1){Status("waiting",peers.Length==0?"Waiting for the selected game's connection.":"Multiple game connections found; packet identity tracking is paused.");await Task.Delay(1500,stop.Token);continue;}
                    var peer=peers[0];var stream=new PacketStream();currentStream=stream;using var capture=new NativePacketCapture(peer);long checkedAt=0;
                    lock(gate)tracker.Reset();Status("syncing","Reading game packets; waiting for a complete stream baseline.");
                    while(!stop.IsCancellationRequested)
                    {
                        var packet=capture.Read(out long at);
                        if(packet is not null&&InboundTcpPacket.Read(packet,capture.LinkType,peer,out uint sequence,out var payload))
                        {
                            foreach(var frame in stream.Add(sequence,payload,at))
                            {
                                if(current!=Interlocked.Read(ref generation))return;
                                PacketDeath? death;lock(gate)death=tracker.Observe(frame,at);if(death is not null)publish(death);
                            }
                        }
                        long now=Environment.TickCount64;if(now-checkedAt>1000)
                        {
                            checkedAt=now;stream.CheckGap(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());var drops=capture.Drops();if(drops.Dropped>0||drops.InterfaceDropped>0){Status("error","Capture loss detected; packet tracking paused. Turn packet tracking off and on to restart.",stream,drops.Dropped,drops.InterfaceDropped);return;}
                            if(!GameTcpPeer.ForProcess(target).Contains(peer)){lock(gate)tracker.Reset();break;}
                            Status(stream.Synchronized?"active":"syncing",stream.Synchronized?"Reading game packets. Killer names appear only when their identity is available.":"Waiting for a complete game packet baseline.",stream);
                        }
                        if(packet is null)await Task.Delay(10,stop.Token);
                    }
                }
            }
            catch(OperationCanceledException)when(stop.IsCancellationRequested){}
            catch(Exception e){if(!stop.IsCancellationRequested&&current==Interlocked.Read(ref generation))Status("error","Packet tracking stopped: "+e.Message,currentStream);}
            finally{lock(gate)if(current==Interlocked.Read(ref generation))tracker.Reset();}
        });
    }
    public void Dispose(){var previous=cancellation;previous?.Cancel();if(previous is not null&&task is not null)_=task.ContinueWith(_=>previous.Dispose());cancellation=null;Interlocked.Increment(ref generation);}
}
