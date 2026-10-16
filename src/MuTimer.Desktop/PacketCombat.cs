using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace MuTimer;

public sealed record PacketActorObservation(int Id,string Name,int? ClassId,int? X,int? Y,long At);
public sealed record PacketWorldContext(string Session, int HeroId, string? HeroName, int MapId, string? Map, long At,
    IReadOnlyList<PacketActorObservation>? Players=null,int? HeroX=null,int? HeroY=null);
public sealed record PacketDamage(long at,int victim_id,uint hp_damage,uint sd_damage,int flags,string kind)
{
    public static PacketDamage? Parse(byte[] frame,long at)
    {
        if(frame.Length!=14||frame[0]!=0xc1||frame[1]!=14||frame[2]!=0xdc)return null;
        uint Word(int offset)=>BinaryPrimitives.ReadUInt16BigEndian(frame.AsSpan(offset,2));
        int category=frame[7]&63;
        string kind=category switch{0=>"normal",1=>"perfect",2=>"excellent",3=>"critical",4=>"reflect",5=>"poison",6=>"DOT",_=>"category "+category};
        if((frame[7]&64)!=0)kind+=" + double";if((frame[7]&128)!=0)kind+=" + alternate display";
        return new(at,(int)(Word(3)&0x7fff),Word(5)|(Word(10)<<16),Word(8)|(Word(12)<<16),frame[7],kind);
    }
}
public sealed record PacketDeath(string type,string id,long at,bool victim_is_self,bool confirmed_pvp,string? killer,
    int victim_id,int? killer_id,string? victim,string? map,string source,string timestamp_precision,int? skill_id,bool packet_verified=true,bool killer_is_self=false,string event_kind="death",
    IReadOnlyList<PacketDamage>? server_damage_samples=null,ulong? server_hp_damage=null,ulong? server_sd_damage=null,
    bool server_damage_truncated=false,bool server_window_observed=false,int? attacker_skill_messages=null,long? attacker_skill_span_ms=null,
    int? class_id=null,string? class_evidence=null,double? distance=null,int? x=null,int? y=null);

// Exact October build constants, recovered at 0067d850. This decoder never sends data.
public static class BlessPacketDecoder
{
    public const string Hash="9d81f75cfe64ffcffb4941a5efeefe646990cdd544277fca16278324a9a67ae6";
    static readonly uint[] Mod={0x1272c,0x1080f,0x12e6b,0x11988},Mult={0x799d,0x818c,0x7942,0xb93f},Xor={0x4e33,0x717a,0x4447,0x7793};
    static uint Bits(ReadOnlySpan<byte> b,int start,int count){uint value=0;for(int i=start;i<start+count;i++)value=(value<<1)|(uint)((b[i/8]>>(7-i%8))&1);return value;}
    public static byte[] Decode(ReadOnlySpan<byte> wire,out int? counter)
    {
        counter=null;if(wire.Length<3||wire[0] is <0xc1 or >0xc4)throw new InvalidDataException("Unknown MU header.");
        int header=wire[0] is 0xc1 or 0xc3?2:3;
        if(wire.Length<=header||(header==2?wire[1]:BinaryPrimitives.ReadUInt16BigEndian(wire.Slice(1,2)))!=wire.Length)throw new InvalidDataException("Invalid MU length.");
        if(wire[0]<0xc3)return wire.ToArray();
        if((wire.Length-header)%11!=0)throw new InvalidDataException("Invalid C3/C4 block length.");
        var content=new List<byte>();
        for(int pos=header;pos<wire.Length;pos+=11)
        {
            var block=wire.Slice(pos,11);var ring=new uint[4];
            for(int i=0;i<4;i++){uint word=Bits(block,18*i,16);ring[i]=((word&255)<<8)|(word>>8)|(Bits(block,18*i+16,2)<<16);}
            for(int i=2;i>=0;i--)ring[i]^=Xor[i]^(ring[i+1]&65535);
            var plain=new byte[8];byte checksum=0xf8;
            for(int i=0;i<4;i++){uint word=unchecked(ring[i]*Mult[i])%Mod[i]^Xor[i];if(i>0)word^=ring[i-1]&65535;BinaryPrimitives.WriteUInt16LittleEndian(plain.AsSpan(i*2,2),(ushort)word);}
            foreach(byte b in plain)checksum^=b;
            if(checksum!=block[10])throw new InvalidDataException("C3/C4 checksum failure.");
            int length=block[9]^block[10]^0x3d;
            if(length is <1 or >8||pos+11<wire.Length&&length!=8)throw new InvalidDataException("Invalid decrypted block length.");
            content.AddRange(plain.Take(length));
        }
        if(content.Count<2)throw new InvalidDataException("Missing C3/C4 counter or opcode.");
        counter=content[0];var result=new byte[header+content.Count-1];result[0]=(byte)(wire[0]-2);
        if(header==2)result[1]=(byte)result.Length;else BinaryPrimitives.WriteUInt16BigEndian(result.AsSpan(1,2),(ushort)result.Length);
        content.CopyTo(1,result,header,content.Count-1);return result;
    }
}

// One selected inbound TCP tuple. Sequence gaps and conflicting overlaps stop capture.
public sealed class PacketStream
{
    readonly Dictionary<long,byte> bytes=new();readonly List<byte> pending=new();
    uint? anchor;long next;long gapAt;bool synchronized;int? expectedCounter;
    public long Frames{get;private set;}public long Encrypted{get;private set;}public long Duplicates{get;private set;}public long SkippedBytes{get;private set;}public long CounterGaps{get;private set;}
    public bool Synchronized=>synchronized;
    public void CheckGap(long at){if(gapAt!=0&&at-gapAt>2000)throw new InvalidDataException("Missing TCP data; reconnect packet tracking to establish a new baseline.");}
    public IReadOnlyList<byte[]> Add(uint sequence,ReadOnlySpan<byte> payload,long at)
    {
        var result=new List<byte[]>();if(payload.IsEmpty)return result;
        anchor??=sequence;long offset=unchecked((int)(sequence-anchor.Value));
        for(int i=0;i<payload.Length;i++)
        {
            long position=offset+i;if(position<next-65536){Duplicates++;continue;}
            if(bytes.TryGetValue(position,out byte old)){if(old!=payload[i])throw new InvalidDataException("Conflicting TCP data; packet tracking paused.");Duplicates++;}
            else if(position>=next)bytes[position]=payload[i];
        }
        while(bytes.TryGetValue(next,out byte b)){pending.Add(b);next++;}
        foreach(long key in bytes.Keys.Where(k=>k<next-65536).ToArray())bytes.Remove(key);
        if(bytes.Keys.Any(k=>k>next)){if(gapAt==0)gapAt=at;CheckGap(at);}else gapAt=0;
        if(bytes.Count>262144||pending.Count>131072)throw new InvalidDataException("Packet buffer limit reached; tracking paused.");
        while(pending.Count>=3)
        {
            int length=Length(pending,0);
            if(!synchronized)
            {
                // Require three adjacent, completely decoded MU frames before emitting anything.
                int found=-1;
                for(int candidate=0;candidate<pending.Count-2;candidate++)
                {
                    int position=candidate;bool valid=true;
                    for(int i=0;i<3;i++)
                    {
                        int size=Length(pending,position);if(size<=0||position+size>pending.Count){valid=false;break;}
                        try{BlessPacketDecoder.Decode(pending.GetRange(position,size).ToArray(),out _);}catch(InvalidDataException){valid=false;break;}position+=size;
                    }
                    if(valid){found=candidate;break;}
                }
                if(found<0)break;if(found>0){pending.RemoveRange(0,found);SkippedBytes+=found;}synchronized=true;length=Length(pending,0);
            }
            if(length==0||length>pending.Count)break;if(length<0)throw new InvalidDataException("MU framing changed; packet tracking paused.");
            byte[] wire=pending.GetRange(0,length).ToArray();var decoded=BlessPacketDecoder.Decode(wire,out int? counter);pending.RemoveRange(0,length);
            if(counter.HasValue){Encrypted++;if(expectedCounter.HasValue&&counter!=expectedCounter){CounterGaps++;throw new InvalidDataException("Encrypted counter gap; packet tracking paused.");}expectedCounter=(counter.Value+1)&255;}
            Frames++;result.Add(decoded);
        }
        return result;
    }
    static int Length(List<byte> bytes,int offset)
    {
        if(bytes.Count-offset<3)return 0;byte kind=bytes[offset];if(kind is <0xc1 or >0xc4)return -1;
        int header=kind is 0xc1 or 0xc3?2:3;int length=header==2?bytes[offset+1]:(bytes[offset+1]<<8)|bytes[offset+2];
        return length<=header?-1:length;
    }
}

public sealed class PacketKillTracker
{
    readonly Dictionary<int,(string Name,long At,int? ClassId)> names=new();readonly Dictionary<int,long> lastDeaths=new();PacketWorldContext? context;int? connectionHero;long sequence;
    readonly List<PacketDamage> damage=new();readonly List<(int Actor,long At)> skills=new();long? coverageAt;long? clippedAt;long? skillClippedAt;
    void ClearEvidence(){names.Clear();lastDeaths.Clear();damage.Clear();skills.Clear();coverageAt=null;clippedAt=null;skillClippedAt=null;}
    public void Context(PacketWorldContext value)
    {
        if(context?.Session!=value.Session){ClearEvidence();connectionHero=null;}context=value;
    }
    public void Reset(){context=null;ClearEvidence();connectionHero=null;}
    public bool IsCurrent(PacketDeath value)=>context is not null&&value.id.StartsWith("packet-death:"+context.Session+":",StringComparison.Ordinal);
    public PacketDeath? Observe(byte[] frame,long at)
    {
        int header=frame[0]==0xc1?2:3;int op=frame[header];
        coverageAt??=at;damage.RemoveAll(item=>at-item.at>5000);skills.RemoveAll(item=>at-item.At>5000);
        if(op==0xf1&&frame.Length==12&&frame[3]==0&&frame[4]==1)connectionHero=BinaryPrimitives.ReadUInt16BigEndian(frame.AsSpan(5,2));
        if(op==0x1c||op==0xf3&&frame.Length>3&&frame[3] is 3 or 4)ClearEvidence();
        var hit=PacketDamage.Parse(frame,at);
        if(hit is not null){damage.Add(hit);if(damage.Count>1024){clippedAt=at;damage.RemoveAt(0);}}
        // These are source-bearing skill animation messages, not an attack-speed stat or hit ownership.
        if(frame[0]==0xc1&&(op==0x19&&frame.Length==9||op==0x1e&&frame.Length==10))
        {
            skills.Add((BinaryPrimitives.ReadUInt16BigEndian(frame.AsSpan(5,2))&0x7fff,at));if(skills.Count>2048){skillClippedAt=at;skills.RemoveAt(0);}
        }
        if(op==0x14&&frame[0]==0xc1&&frame.Length>=4&&frame.Length==4+2*frame[3])for(int i=4;i<frame.Length;i+=2)names.Remove(BinaryPrimitives.ReadUInt16BigEndian(frame.AsSpan(i,2))&0x7fff);
        // Each entry is 36 bytes plus its visible-effect list. Bless can append one zero byte.
        // Stage all mappings and only commit after the entire variable-length packet validates.
        if(op==0x12&&frame[0]==0xc2&&frame.Length>=41&&frame[4]>0)
        {
            var mappings=new List<(int Id,string Name,int? ClassId)>();int offset=5;bool valid=BinaryPrimitives.ReadUInt16BigEndian(frame.AsSpan(1,2))==frame.Length;
            for(int index=0;valid&&index<frame[4];index++)
            {
                if(offset+36>frame.Length){valid=false;break;}
                int next=offset+36+frame[offset+35];if(next>frame.Length){valid=false;break;}
                var field=frame.AsSpan(offset+22,10);int end=field.IndexOf((byte)0);if(end<0)end=10;
                var chars=field.Slice(0,end).ToArray();
                int family=(frame[offset+4]>>3)>>2;
                if(chars.Length>0&&chars.All(b=>b>=33&&b<=126))mappings.Add((BinaryPrimitives.ReadUInt16BigEndian(frame.AsSpan(offset,2))&0x7fff,Encoding.ASCII.GetString(chars),family is >=0 and <=6?family:null));
                offset=next;
            }
            valid&=offset==frame.Length||offset+1==frame.Length&&frame[offset]==0;
            if(valid)foreach(var mapping in mappings)names[mapping.Id]=(mapping.Name,at,mapping.ClassId);
        }
        if(op!=0x17||frame[0]!=0xc1||frame.Length!=9||context is null||at-context.At is <0 or >2500||context.HeroId<0)return null;
        int victim=BinaryPrimitives.ReadUInt16BigEndian(frame.AsSpan(3,2)),killer=BinaryPrimitives.ReadUInt16BigEndian(frame.AsSpan(7,2));
        bool self=victim==context.HeroId,given=killer==context.HeroId&&!self;
        if(!self&&!given||connectionHero.HasValue&&connectionHero!=context.HeroId||lastDeaths.TryGetValue(victim,out long previous)&&at-previous<1500)return null;
        foreach(int key in lastDeaths.Where(pair=>at-pair.Value>10000).Select(pair=>pair.Key).ToArray())lastDeaths.Remove(key);
        lastDeaths[victim]=at;(string Name,long At,int? ClassId)? Identity(int id)=>names.TryGetValue(id,out var mapping)&&at-mapping.At is >=0 and <=20000?mapping:null;
        var killerIdentity=Identity(killer);string? name=given?context.HeroName:killerIdentity?.Name,victimName=self?context.HeroName:Identity(victim)?.Name;
        // An unknown outgoing target might be a monster. Only character-list evidence makes it a PvP kill.
        if(given&&victimName is null)return null;
        var received=damage.Where(item=>item.victim_id==victim&&at-item.at is >=0 and <=5000).OrderBy(item=>item.at).ToArray();
        var animations=skills.Where(item=>item.Actor==killer&&at-item.At is >=0 and <=5000).OrderBy(item=>item.At).ToArray();
        bool clipped=clippedAt.HasValue&&at-clippedAt.Value<=5000||received.Length>200;
        received=received.TakeLast(200).ToArray();
        ulong? hpDamage=received.Length==0?null:received.Aggregate(0UL,(sum,item)=>sum+item.hp_damage);
        ulong? sdDamage=received.Length==0?null:received.Aggregate(0UL,(sum,item)=>sum+item.sd_damage);
        var matchingActors=context.Players?.Where(actor=>actor.Id==killer&&actor.Name==name&&at-actor.At is >=0 and <=1500).Take(2).ToArray();
        var actor=matchingActors?.Length==1?matchingActors[0]:null;
        int? actorClass=actor?.ClassId is >=0 and <=6?actor.ClassId:killerIdentity?.ClassId;
        string? classEvidence=actor?.ClassId is >=0 and <=6?"Stable client-observed character class; ID and name match decoded killer":killerIdentity?.ClassId is not null?"Decoded C2/12 appearance; same fresh entry supplies killer ID and name":null;
        double? distance=self&&context.HeroX is int hx&&context.HeroY is int hy&&actor?.X is int ax&&actor.Y is int ay?Math.Sqrt((hx-ax)*(hx-ax)+(hy-ay)*(hy-ay)):null;
        bool cadence=animations.Length>=3&&animations[^1].At-animations[0].At>=1000&&(!skillClippedAt.HasValue||at-skillClippedAt.Value>5000);
        // A wire ID proves the source reference; a nearby player never supplies that ID.
        var result=new PacketDeath(given?"playerKill":"pvpDeath","packet-death:"+context.Session+":"+(++sequence),at,self,killer!=victim&&(given?victimName is not null:name is not null),name,
            victim,killer,victimName,context.Map,"Decoded C1/17; "+(given?"killer ID matches selected hero; victim name "+(victimName is null?"unknown":"from decoded player entry"):name is null?"killer name unavailable":"killer ID matched an earlier decoded player entry"),"Local packet arrival time",BinaryPrimitives.ReadUInt16BigEndian(frame.AsSpan(5,2)),true,given,given?"kill":"death",
            received,hpDamage,sdDamage,clipped,coverageAt.HasValue&&at-coverageAt.Value>=5000&&!clipped,
            cadence?animations.Length:null,cadence?animations[^1].At-animations[0].At:null,
            self?actorClass:null,self?classEvidence:null,distance,self?context.HeroX:null,self?context.HeroY:null);
        damage.RemoveAll(item=>item.victim_id==victim);if(self)coverageAt=at;
        return result;
    }
}
