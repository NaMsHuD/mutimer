using MuTimer;
using System.Text.Json;
using System.Buffers.Binary;
int checks=0;
void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);checks++;}
void Refuses(Action action,string name){try{action();}catch(InvalidDataException){Check(true,name);return;}throw new Exception("Accepted "+name);}
var vectors=JsonDocument.Parse(File.ReadAllText("scripts/packet-diagnostics/fixtures/c3-bless-receive.json"));
foreach(var vector in vectors.RootElement.GetProperty("cases").EnumerateArray())Check(Convert.ToHexString(BlessPacketDecoder.Decode(Convert.FromHexString(vector.GetProperty("wireHex").GetString()!),out _))==vector.GetProperty("decodedHex").GetString(),"Captured combat C3 vector");
Refuses(()=>BlessPacketDecoder.Decode(Convert.FromHexString("C30D5BD504444F9D302C10FACE"),out _),"Checksum corruption");
Refuses(()=>BlessPacketDecoder.Decode(new byte[]{0xc3,4,0,0},out _),"Invalid block length");
var plain=Convert.FromHexString("C109174BE2000E4E15");
var stream=new PacketStream();var three=plain.Concat(plain).Concat(plain).ToArray();
Check(stream.Add(100,three.AsSpan(0,5),1000).Count==0,"Partial frame waits");
Check(stream.Add(105,three.AsSpan(5),1001).Count==3&&stream.Frames==3,"Three-frame baseline reconstructs split data");
Check(stream.Add(100,three,1002).Count==0&&stream.Duplicates==three.Length,"Retransmission deduplicated");
Refuses(()=>stream.Add(100,new byte[]{0},1003),"Conflicting overlap");
var gap=new PacketStream();gap.Add(100,three,1000);gap.Add(200,plain,1001);Refuses(()=>gap.CheckGap(4002),"Gap timeout");
var sync=new PacketStream();Check(sync.Add(1,new byte[]{0xc2,0xff,0xff,0,1,2}.Concat(three).ToArray(),1000).Count==3&&sync.SkippedBytes==6,"Midstream false incomplete header does not stall synchronization");
var wrap=new PacketStream();wrap.Add(0xfffffff8,three.AsSpan(0,8),1000);Check(wrap.Add(0,three.AsSpan(8),1001).Count==3,"TCP sequence wrap");
var tracker=new PacketKillTracker();tracker.Context(new("session",19426,"ChuinonVN",110,"Arkania",1000));
var namePacket=Convert.FromHexString("C2005912024E15E13D183AFF33333F0000060204F9A0F000000000526169676F7200000000E24153075752818283843E4A78E03D30141622292F1756F60316E80001110100007231636F000000000000E03F53055781828384");
tracker.Observe(namePacket,1000);Check(tracker.Observe(plain,1100) is {killer:"Raigor",confirmed_pvp:true,victim_id:19426},"Death identifies Raigor from decoded ID/name");
Check(tracker.Observe(plain,1200) is null,"Repeated death deduplicated");
Check(tracker.Observe(Convert.FromHexString("C109174E1500014BE2"),1250) is {type:"playerKill",victim:"Raigor",killer_is_self:true,confirmed_pvp:true},"Own PvP kill requires a decoded character victim");
var multiTracker=new PacketKillTracker();multiTracker.Context(new("multi",19426,"ChuinonVN",110,"Arkania",1000));
var multiPlayers=Convert.FromHexString("C2005D12024BD52EBC193BFF33333F1B6D87002CD1A0F000000800496D62616C616E6365002EBC130A818283843E52020106044DC13BB1193AFF22222F17594602FC00A0F00000000050686165746F6E0000003BB13306578182838404");
multiTracker.Observe(multiPlayers,1000);Check(multiTracker.Observe(Convert.FromHexString("C109174BE200014DC1"),1100) is {killer:"Phaeton",confirmed_pvp:true,class_id:0,class_evidence:not null},"Variable C2/12 entries identify a killer and class beyond the first player");
var trailingTracker=new PacketKillTracker();trailingTracker.Context(new("trailing",19426,"ChuinonVN",110,"Arkania",1000));
var trailingZero=Convert.FromHexString("C2003412014BD52EBC193BFF33333F1B6D87002CD1A0F000000800496D62616C616E6365002EBC130A818283843E520201060400");
trailingTracker.Observe(trailingZero,1000);Check(trailingTracker.Observe(Convert.FromHexString("C109174BE200014BD5"),1100) is {killer:"Imbalance",confirmed_pvp:true,class_id:0},"Bless optional C2/12 trailing zero is accepted after a complete entry");
var malformedTracker=new PacketKillTracker();malformedTracker.Context(new("malformed",19426,"ChuinonVN",110,"Arkania",1000));
var truncatedPlayers=multiPlayers[..^1];BinaryPrimitives.WriteUInt16BigEndian(truncatedPlayers.AsSpan(1,2),(ushort)truncatedPlayers.Length);
malformedTracker.Observe(truncatedPlayers,1000);Check(malformedTracker.Observe(Convert.FromHexString("C109174BE200014DC1"),1100) is {killer:null,confirmed_pvp:false},"Truncated variable player packet cannot partially publish a name");
Check(tracker.Observe(Convert.FromHexString("C10917012300014BE2"),1260) is null,"Unknown outgoing target is not invented as a player kill");
tracker.Context(new("new-map",19426,"ChuinonVN",2,"Devias",1300));Check(tracker.Observe(plain,1400) is {killer:null,confirmed_pvp:false},"Map change clears killer mapping");
tracker.Reset();tracker.Context(new("session",19426,"ChuinonVN",110,"Arkania",1000));tracker.Observe(namePacket,1000);tracker.Context(new("session",19426,"ChuinonVN",110,"Arkania",22000));Check(tracker.Observe(plain,22000) is {killer:null},"Stale player identity remains unknown");
tracker.Reset();tracker.Context(new("session",19426,"ChuinonVN",110,"Arkania",1000));tracker.Observe(namePacket,1000);tracker.Observe(Convert.FromHexString("C10614014E15"),1050);Check(tracker.Observe(plain,1100) is {killer:null},"Viewport removal invalidates identity");
tracker.Reset();tracker.Context(new("session",19426,"ChuinonVN",110,"Arkania",1000));Check(tracker.Observe(plain,5000) is null,"Stale world context rejects self attribution");
var folder="artifacts/packet-diagnostics/bless-test-wire-2";
byte[] Hit(int victim,uint hp,uint sd,byte flags=0)
{
 var bytes=new byte[14];bytes[0]=0xc1;bytes[1]=14;bytes[2]=0xdc;bytes[7]=flags;
 void Word(int offset,uint value)=>BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(offset,2),(ushort)value);
 Word(3,(uint)victim);Word(5,hp&65535);Word(10,hp>>16);Word(8,sd&65535);Word(12,sd>>16);return bytes;
}
Check(PacketDamage.Parse(Hit(0xcbe2,0x11234,0x25678,0xc0),1000) is {victim_id:19426,hp_damage:0x11234,sd_damage:0x25678,flags:192,kind:"normal + double + alternate display"},"Full-width server HP/SD values, victim flag and display flags are decoded");
Check(PacketDamage.Parse(new byte[15],1000) is null,"Unknown extended damage layout is not guessed");
tracker.Reset();tracker.Context(new("combat",19426,"ChuinonVN",110,"Arkania",1000,new[]{new PacketActorObservation(19989,"Raigor",1,103,104,2300)},100,100));tracker.Observe(namePacket,1000);
tracker.Observe(Hit(19426,250,700),1200);tracker.Observe(Hit(19989,9000,9000),1300);tracker.Observe(Hit(19426,500,800,3),1400);
foreach(long time in new[]{1000L,1500L,2200L})tracker.Observe(Convert.FromHexString("C10A1E000E4E15DF4E0D"),time);
tracker.Context(new("combat",19426,"ChuinonVN",110,"Arkania",2400,new[]{new PacketActorObservation(19989,"Raigor",1,103,104,2300)},100,100));
var rich=tracker.Observe(plain,2500)!;
Check(rich.server_damage_samples?.Count==2&&rich.server_hp_damage==750&&rich.server_sd_damage==1500,"Death contains victim-only server damage, without observer double counting");
Check(rich.attacker_skill_messages==3&&rich.attacker_skill_span_ms==1200,"Cadence uses killer source-bearing messages and stays distinct from actual speed");
Check(rich is {class_id:1,distance:5,x:100,y:100}&&rich.class_evidence is not null,"Fresh identity-matched client class and tile distance enrich a death");
var formatted=DeathLogFormatter.Format(JsonSerializer.SerializeToElement(rich));
Check(formatted.Message.Contains("Last server hit: HP 500 · SD 800 · critical")&&formatted.Message.Contains("Death skill ID: 14"),"Popup fills last server hit, category and skill ID");
Check(formatted.Message.Contains("not the attack-speed stat")&&formatted.Message.Contains("level, defense, attack-speed stat: unavailable"),"Unsupported attacker stats are explained rather than invented");
var packetClassPresentation=DeathLogFormatter.Format(JsonSerializer.SerializeToElement(multiTracker.Observe(Convert.FromHexString("C109174BE200014DC1"),3000)!));
Check(packetClassPresentation.Message.Contains("Dark Wizard (decoded player packet)"),"Popup labels packet-derived class evidence accurately");
foreach(bool stale in new[]{false,true})
{
 tracker.Context(new("actor-guard-"+stale,19426,"ChuinonVN",110,"Arkania",5000,new[]{new PacketActorObservation(19989,stale?"Raigor":"DifferentName",1,103,104,stale?1000:5000)},100,100));tracker.Observe(namePacket,4000);
 var guarded=tracker.Observe(plain,5000);
 Check(guarded is {class_id:0,distance:null}&&guarded.class_evidence?.StartsWith("Decoded C2/12 appearance",StringComparison.Ordinal)==true,stale?"Stale actor snapshot cannot replace packet class or fill distance":"Mismatched memory name cannot replace packet class or fill distance");
}
tracker.Context(new("combat-next",19426,"ChuinonVN",2,"Devias",3000));var reset=tracker.Observe(plain,3100)!;
Check(reset.server_damage_samples?.Count==0&&reset.attacker_skill_messages is null&&reset.class_id is null,"Damage, cadence and actor enrichment reset with map/session");
tracker.Reset();tracker.Context(new("damage-cap",19426,"ChuinonVN",110,"Arkania",1000));for(int i=0;i<1025;i++)tracker.Observe(Hit(19426,1,2),1100+i);
Check(tracker.Observe(plain,2200) is {server_damage_truncated:true,server_window_observed:false,server_hp_damage:200,server_sd_damage:400},"Bounded damage snapshot reports truncation and retained totals");
if(Directory.Exists(folder))
{
 var rows=File.ReadAllLines(Path.Combine(folder,"wire.jsonl")).Select(line=>JsonSerializer.Deserialize<JsonElement>(line)).ToArray();
 var expected=File.ReadAllLines(Path.Combine(folder,"decoded.jsonl")).Select(line=>JsonSerializer.Deserialize<JsonElement>(line).GetProperty("hex").GetString()).ToArray();
 Check(rows.Select(r=>Convert.ToHexString(BlessPacketDecoder.Decode(Convert.FromHexString(r.GetProperty("hex").GetString()!),out _))).SequenceEqual(expected),"All 2382 actual MU frames match validated Python decoder");
 if(args.Length>0)
 {
  var peer=new GameTcpPeer("192.168.8.126",52514,"37.59.18.58",56080);var tcp=new PacketStream();var kill=new PacketKillTracker();var decoded=new List<string>();var deaths=new List<PacketDeath>();
  using var capture=new NativePacketCapture(args[0]);
  while(true)
  {
   byte[]? packet;long at;try{packet=capture.Read(out at);}catch(EndOfStreamException){break;}
   if(packet is null||!InboundTcpPacket.Read(packet,capture.LinkType,peer,out uint sequence,out var payload))continue;
   kill.Context(new("replay",19426,"ChuinonVN",110,"Arkania",at));
   foreach(var frame in tcp.Add(sequence,payload,at)){decoded.Add(Convert.ToHexString(frame));var death=kill.Observe(frame,at);if(death is not null)deaths.Add(death);}
  }
  Check(decoded.SequenceEqual(expected),"Native Npcap file reader + Ethernet/IP/TCP parsing + reassembly matches all 2382 frames");
  Check(tcp.Encrypted==102&&tcp.CounterGaps==0,"Native pipeline decrypts 101 C3 and 1 C4 without counter gaps");
  Check(deaths.Count(death=>death.victim_is_self)==1&&deaths.Single(death=>death.victim_is_self) is {killer:"Raigor",victim_id:19426,killer_id:19989,confirmed_pvp:true},"Native complete pipeline emits one named self death");
  Check(deaths.Where(death=>death.killer_is_self).All(death=>death.confirmed_pvp&&death.victim is not null),"Native pipeline only publishes outgoing PvP kills with a decoded character identity");
  var selfDeath=deaths.Single(death=>death.victim_is_self);
  Check(selfDeath.server_damage_samples?.LastOrDefault() is {hp_damage:2283,sd_damage:2790,kind:"normal"},"Real Raigor capture supplies last server hit HP 2283 / SD 2790");
  Check(selfDeath.server_window_observed&&selfDeath.server_hp_damage>0&&selfDeath.server_sd_damage>0,"Real replay preserves the captured five-second damage window");
  File.WriteAllText("artifacts/packet-death-0.13.8-example.json",JsonSerializer.Serialize(selfDeath,new JsonSerializerOptions{WriteIndented=true}));
  File.WriteAllText("artifacts/packet-death-0.13.8-preview.txt",DeathLogFormatter.Format(JsonSerializer.SerializeToElement(selfDeath)).Message);
  Console.WriteLine(JsonSerializer.Serialize(deaths.Single(death=>death.victim_is_self)));
 }
}
if(args.Contains("--live-smoke"))
{
 var peer=new GameTcpPeer("192.168.8.126",9,"192.0.2.1",9);using var capture=new NativePacketCapture(peer);var clock=System.Diagnostics.Stopwatch.StartNew();int received=0;
 while(clock.ElapsedMilliseconds<300){if(capture.Read(out _) is not null)received++;Thread.Sleep(10);}
 var drops=capture.Drops();Check(received==0,"Direct live Npcap opens, filters, polls, reads statistics and closes without external apps (test-only tuple)");
}
Console.WriteLine($"{checks} packet checks passed.");
