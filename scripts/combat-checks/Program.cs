using MuTimer;
using System.Buffers.Binary;
int checks=0;
void Check(bool value,string text){if(!value)throw new Exception(text);Console.WriteLine("PASS "+text);checks++;}
void F(byte[] bytes,int at,float value)=>BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(at),BitConverter.SingleToInt32Bits(value));
var stats=new byte[64];for(int i=0;i<5;i++)BinaryPrimitives.WriteUInt16LittleEndian(stats.AsSpan(i*2),(ushort)(100+i));BinaryPrimitives.WriteUInt32LittleEndian(stats.AsSpan(16),5000);BinaryPrimitives.WriteUInt32LittleEndian(stats.AsSpan(24),6000);BinaryPrimitives.WriteUInt32LittleEndian(stats.AsSpan(60),7000);
Check(CombatParser.Stats(stats,stats) is {Strength:100,Agility:101,Vitality:102,Energy:103,Command:104,MaxHp:5000,MaxMana:6000,MaxAg:7000},"exact base stats and resource offsets decoded");
var torn=(byte[])stats.Clone();torn[4]++;Check(CombatParser.Stats(stats,torn) is null,"torn stats rejected");Check(CombatParser.Stats(new byte[64],new byte[64]) is null,"uninitialized stats rejected");
var bytes=new byte[CombatParser.PointsSize];bytes[0]=1;BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4),500);F(bytes,0x14,1200);F(bytes,0x18,3400);F(bytes,0x1c,200);F(bytes,0x20,0);F(bytes,0x24,1);F(bytes,0x28,.6f);F(bytes,0x10,50);F(bytes,0x54,10);
var point=CombatParser.Points(bytes,bytes).Single();Check(point.Value==500&&CombatParser.Kind(point)=="excellent","actual point table decodes excellent palette");
torn=(byte[])bytes.Clone();torn[4]++;Check(CombatParser.Points(bytes,torn).Count==0,"torn damage value rejected");
Check(CombatParser.Kind(point with {R=1,G=0,B=0}) is null,"incoming red numbers excluded");Check(CombatParser.Kind(point with {R=.8f,G=1,B=0}) is null,"SD numbers excluded");
Check(CombatParser.Kind(point with {R=0,G=1,B=1})=="perfect","cyan remains perfect rather than invented ignore proc");
var target=new CombatTarget(1,2,"Worm",1200,3400);var tracker=new CombatPointTracker();
Check(tracker.Observe("session",target,new[]{point},100).Count==0,"existing point primed without replay");Check(tracker.Observe("session",target,new[]{point},200).Count==0,"unchanged live point not counted twice");
tracker.Observe("session",target,Array.Empty<DamagePoint>(),300);Check(tracker.Observe("session",target,new[]{point},400).Single().Damage==500,"new point records target damage");
Check(tracker.Observe("session",target,new[]{point with {Gravity=9}},500).Count==0,"normal gravity movement is not a new hit");Check(tracker.Observe("session",target,new[]{point with {Gravity=10}},600).Count==1,"observed slot reuse restarts only on gravity reset");
Check(tracker.Observe("session",target,new[]{point},1700).Count==0,"polling gap discards baseline");Check(tracker.Observe("other",target,new[]{point},1800).Count==0,"new context discards points");
tracker.Observe("other",target,Array.Empty<DamagePoint>(),1900);Check(tracker.Observe("other",target,new[]{point with {X=1210}},2000).Count==0,"other target position excluded");
tracker.Observe("other",target,Array.Empty<DamagePoint>(),2100);
var dark=point with {Slot=0,R=-.4f,G=.6f,B=.2f};var middle=point with {Slot=1,Z=210,R=-.2f,G=.8f,B=.4f,Scale=55};var main=point with {Slot=2};
var collapsed=tracker.Observe("other",target,new[]{dark,middle,main},2200);Check(collapsed.Count==1&&collapsed[0].DoubleVisual&&collapsed[0].Damage==500,"complete double visual triple counted once");
tracker.Observe("other",target,Array.Empty<DamagePoint>(),2300);var compact=tracker.Observe("other",target,new[]{point with {Slot=0,Value=250,Scale=70,Gravity=8.2f},point with {Slot=1,Value=250,Scale=70,Gravity=8.2f,Z=275}},2400);
Check(compact.Count==2&&compact.All(item=>item.Compact&&!item.DoubleVisual)&&compact.Sum(item=>item.Damage)==500,"compact split preserves sum without inventing double proc");
tracker.Observe(null,null,Array.Empty<DamagePoint>(),2500);Check(tracker.Observe("other",target,new[]{point},2600).Count==0,"unreadable interval does not replay old point");
byte[] Mp3(int frames){var size=417;var audio=new byte[size*frames];for(int i=0;i<frames;i++){audio[i*size]=0xff;audio[i*size+1]=0xfb;audio[i*size+2]=0x90;}return audio;}
var mp3=Mp3(4);NotificationAudio.Validate(mp3,".mp3");Check(true,"MPEG1 layer III frames accepted");
var tagged=new byte[mp3.Length+14];"ID3"u8.CopyTo(tagged);tagged[3]=4;tagged[9]=4;mp3.CopyTo(tagged,14);NotificationAudio.Validate(tagged,".mp3");Check(true,"ID3 metadata length handled");
bool Reject(byte[] data,string extension){try{NotificationAudio.Validate(data,extension);return false;}catch(InvalidDataException){return true;}}
Check(Reject(mp3[..^10],".mp3"),"truncated MP3 rejected");Check(Reject(Mp3(1200),".mp3"),"over-30-second MP3 rejected");Check(Reject(mp3,".exe"),"non-audio extension rejected");tagged[9]=0xff;Check(Reject(tagged,".mp3"),"invalid ID3 synchsafe length rejected");
if(args.Length>0){NotificationAudio.Validate(File.ReadAllBytes(args[0]),".mp3");Check(true,"real encoder-generated VBR MP3 accepted");}
Console.WriteLine($"{checks}/{checks} combat/audio model checks passed. Live Windows reads and decoding remain untested.");
