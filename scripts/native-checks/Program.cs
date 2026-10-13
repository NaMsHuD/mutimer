using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using MuTimer;

int checks = 0;
void Check(bool condition, string name) { if (!condition) throw new Exception(name); checks++; Console.WriteLine("PASS " + name); }
byte[] Table(float dead = 0, int slot = 1, int id = 20, string name = "Bullfighter Conqueror", byte live = 1, byte kind = 2)
{
    var bytes = new byte[BlessClientProfile.TableSize]; int offset = slot * BlessClientProfile.CharacterSize;
    BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(offset + BlessClientProfile.Key), (short)id);
    BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(offset + BlessClientProfile.MonsterType), 799);
    BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(offset + BlessClientProfile.Dead), BitConverter.SingleToInt32Bits(dead));
    BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(offset + BlessClientProfile.TileX), 125);
    BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(offset + BlessClientProfile.TileY), 130);
    Encoding.ASCII.GetBytes(name).CopyTo(bytes, offset + BlessClientProfile.Name);
    bytes[offset + BlessClientProfile.Live] = live; bytes[offset + BlessClientProfile.Kind] = kind;
    bytes[offset + BlessClientProfile.Visible] = 1; return bytes;
}
var alive = Table(); var corpse = Table(1); var absent = Table(live: 0);
List<MonsterObservation> Parse(byte[] a, byte[]? b = null) => BlessMemoryParser.ParseStable(a, b ?? a);
var monster = Parse(alive).Single();
var invalidPosition = Table(1, name: "Ancient Lord (E)");
BinaryPrimitives.WriteInt32LittleEndian(invalidPosition.AsSpan(BlessClientProfile.CharacterSize + BlessClientProfile.TileX), -1);
var noPosition = Parse(invalidPosition).Single();
Check(!noPosition.Alive && !noPosition.HasPosition && JsonSerializer.SerializeToElement(noPosition.Wire(true)).GetProperty("position").ValueKind == JsonValueKind.Null, "invalid coordinates do not discard a stable death");
var moving = Table();
BinaryPrimitives.WriteInt32LittleEndian(moving.AsSpan(BlessClientProfile.CharacterSize + BlessClientProfile.TileX), 126);
Check(!Parse(alive, moving).Single().HasPosition, "torn coordinates are omitted while stable identity and life state remain readable");
Check(monster.Alive && monster.Visible && monster.Id == 20 && monster.Name == "Bullfighter Conqueror" && monster.X == 125, "actual x86 layout decodes alive monster");
Check(!Parse(corpse).Single().Alive && Parse(absent).Count == 0 && Parse(Table(kind: 1)).Count == 0, "dead, removed and player states stay distinct");
Check(Parse(alive, corpse).Count == 0 && Parse(alive, Table(id: 21)).Count == 0 && Parse(alive, Table(name: "Soldier")).Count == 0, "torn death or identity reads rejected");
Check(Parse(Table(float.NaN)).Count == 0 && Parse(Table(-1)).Count == 0, "invalid death fields rejected");
bool incomplete = false; try { Parse(new byte[10]); } catch (InvalidDataException) { incomplete = true; }
Check(incomplete, "partial tables rejected");
var duplicate = (byte[])alive.Clone(); alive.AsSpan(BlessClientProfile.CharacterSize, BlessClientProfile.CharacterSize).CopyTo(duplicate.AsSpan(2 * BlessClientProfile.CharacterSize));
bool duplicateRejected = false; try { Parse(duplicate); } catch (InvalidDataException) { duplicateRejected = true; }
Check(duplicateRejected, "duplicate live IDs rejected");

DateTimeOffset utc = DateTimeOffset.Parse("2026-10-12T10:00:00Z");
ObservationBatch Sample(BlessObservationTracker tracker, byte[] bytes, long tick, int map = 106, ulong hero = 123, int scene = 5, bool active = true) =>
    tracker.Observe(scene, map, map == 106 ? "Ruined Lorencia" : "Dungeon", hero, active, Parse(bytes), tick, utc.AddMilliseconds(tick));
string[] Events(ObservationBatch batch) => JsonSerializer.SerializeToElement(batch.Events).EnumerateArray().Select(item => item.GetProperty("event").GetString()!).ToArray();
var tracker = new BlessObservationTracker();
var dungeonTracker = new BlessObservationTracker();
Sample(dungeonTracker, Table(name: "Ancient Lord (E)"), 100, map: 1);
Check(Sample(dungeonTracker, invalidPosition, 200, map: 1).DeathCount == 1, "Dungeon death transition survives an unavailable position");
Check(Sample(tracker, corpse, 100).DeathCount == 0, "startup corpse is baseline only");
Sample(tracker, alive, 200);
var killed = Sample(tracker, corpse, 300);
Check(killed.DeathCount == 1 && Events(killed).Contains("killed") && Sample(tracker, Table(2), 400).DeathCount == 0, "one death per alive to dead transition");
Check(Sample(tracker, absent, 500).DeathCount == 0 && Sample(tracker, corpse, 600).DeathCount == 0, "disappearance and returning corpse never count as kills");
Sample(tracker, alive, 700); Check(Sample(tracker, corpse, 800).DeathCount == 1, "new alive generation can die again");
Sample(tracker, alive, 900); Check(Sample(tracker, corpse, 2500).DeathCount == 0, "long polling gap discards baseline");
Sample(tracker, alive, 2600); Check(Sample(tracker, corpse, 2700, map: 1).DeathCount == 0, "map changes do not replay deaths");
Sample(tracker, alive, 2800); Check(Sample(tracker, corpse, 2900, hero: 456).DeathCount == 0, "character changes discard baseline");
Sample(tracker, alive, 3000); Check(Sample(tracker, Table(1, slot: 2), 3100).DeathCount == 0, "slot reuse cannot inherit prior identity");
Sample(tracker, alive, 3200); Check(Sample(tracker, Table(1, name: "Soldier"), 3300).DeathCount == 0, "name change cannot inherit prior identity");
Sample(tracker, alive, 3400); var noWorld = Sample(tracker, corpse, 3500, scene: 4);
Check(noWorld.DeathCount == 0 && JsonSerializer.SerializeToElement(noWorld.Snapshot).GetProperty("nearby").GetArrayLength() == 0, "character selection scene clears observations");
var hidden = Sample(new BlessObservationTracker(), alive, 100, active: false);
Check(!JsonSerializer.SerializeToElement(hidden.Snapshot).GetProperty("nearby")[0].GetProperty("in_view").GetBoolean(), "background game cannot produce sighting notifications");
var localEvent = JsonSerializer.SerializeToElement(killed.Events).EnumerateArray().Single(item => item.GetProperty("event").GetString() == "killed");
Check(localEvent.GetProperty("timing").GetString() == "local-observation" && localEvent.GetProperty("time").GetString() == utc.AddMilliseconds(300).ToString("O"), "death timestamp explicitly uses local observation time");

// Exercise the installed client's std::map<int,std::string> text lookup with real node offsets.
var memory = new Dictionary<uint, byte[]>(); uint head = 0x10000, root = 0x20000, right = 0x30000, text = 0x40000;
byte[] Header(uint parent) { var b = new byte[12]; BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(4), parent); return b; }
byte[] Node(int key, string name, uint next = 0)
{
    var b = new byte[0x2c]; BinaryPrimitives.WriteUInt32LittleEndian(b, head);
    BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(8), next == 0 ? head : next);
    BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(0x10), key);
    BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(0x24), name.Length);
    BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(0x28), name.Length < 16 ? 15 : 31);
    if (name.Length < 16) Encoding.ASCII.GetBytes(name).CopyTo(b, 0x14);
    else { BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(0x14), text); memory[text] = Encoding.ASCII.GetBytes(name); }
    return b;
}
var tree = new byte[4]; BinaryPrimitives.WriteUInt32LittleEndian(tree, head); memory[BlessClientProfile.TextTree] = tree;
memory[head] = Header(root); memory[root] = Node(31, "Dungeon", right); memory[right] = Node(37, "Abyssal Sanctuary");
byte[] Read(uint address, int size) => memory[address].AsSpan(0, size).ToArray();
Check(BlessMapNames.Resolve(1, (_, _) => throw new Exception()) == "Dungeon", "Dungeon native identity does not depend on readable localized text");
Check(BlessMapNames.Resolve(7, Read) == "Abyssal Sanctuary", "localized map lookup handles heap strings");
Check(BlessMapNames.Resolve(106, (_, _) => throw new Exception()) == "Ruined Lorencia" && BlessMapNames.Resolve(118, Read) == "Land of Trial 2", "Bless custom map IDs use binary-derived labels");
Check(BlessMapNames.Resolve(2, Read) is null && BlessMapNames.Resolve(200, Read) is null, "unknown map label never guessed");
BinaryPrimitives.WriteUInt32LittleEndian(memory[root].AsSpan(8), root);
Check(BlessMapNames.Resolve(7, Read) is null, "cyclic text tree fails closed");
var allowed=new HashSet<string>(ValuableItems.Ids);var policy=new PickupOptions(true,allowed);var point=new WorldPoint(1000,1000,0);
GroundDrop Drop(int slot,string? name="Jewel of Bless",int level=0,float dx=50,bool visible=true)=>new(slot,1,level,name,visible,new WorldPoint(1000+dx,1000,0));
PickupDecision Decide(GroundDrop[] items,bool foreground=true,bool stationary=true,bool builtin=true,bool chat=false,bool busy=false,bool key=false)=>LegacyPolicyComparison(policy,point,items,foreground,stationary,builtin,chat,busy,key);
Check(Decide(new[]{Drop(0)}).Status=="ready","selected jewel in reach can request Space");
Check(Decide(new[]{Drop(0,"Zen"),Drop(1)}).Status=="blocked-item","Space order blocker prevents collecting an unselected item");
Check(Decide(new[]{Drop(0,dx:251),Drop(1)}).Status=="ready","selected native first target inside the 3-tile no-walk Space range is not blocked by an artificial 1.5-tile cap");
Check(Decide(new[]{Drop(0,dx:300)}).Status=="no-drop"&&Decide(new[]{Drop(0,visible:false)}).Status=="no-drop","exact Space radius and visibility gates respected");
Check(Decide(new[]{Drop(0,"Devil's Eye",5)}).Status=="ready"&&Decide(new[]{Drop(0,"Devil's Eye",7)}).Status=="blocked-item","ingredient levels are filtered exactly");
Check(ValuableItems.Match("Jewel of Ancient Harmony",0)=="jewel-ancient-harmony"&&ValuableItems.Match("Bless of Guardian",0)=="blessing-guardian"&&ValuableItems.Match("Splinter of Armor",0)=="splinter-armor","Bless-specific names matched without guessed IDs");
Check(Decide(new[]{Drop(0)},foreground:false).Status=="background"&&Decide(new[]{Drop(0)},stationary:false).Status=="moving"&&Decide(new[]{Drop(0)},builtin:false).Status=="ready","foreground and stationary gates remain; built-in toggle does not disable MuTimer");
Check(Decide(new[]{Drop(0)},chat:true).Status=="user-input"&&Decide(new[]{Drop(0)},key:true).Status=="user-input"&&Decide(new[]{Drop(0)},busy:true).Status=="waiting-server","typing, physical keys and pending server request suppress pickup");
Check(LegacyPolicyComparison(new(false,allowed),point,new[]{Drop(0)},true,true,true,false,false,false).Status=="off"&&LegacyPolicyComparison(new(true,new HashSet<string>()),point,new[]{Drop(0)},true,true,true,false,false,false).Status=="blocked-item","disabled master and individual filters do not request pickup");
var dropTable=new byte[WorldParser.DropTableSize];dropTable[0x70]=dropTable[0x78]=1;BinaryPrimitives.WriteUInt16LittleEndian(dropTable.AsSpan(2),123);BinaryPrimitives.WriteInt32LittleEndian(dropTable.AsSpan(4),5<<3|3);
void Float(byte[] bytes,int at,float value)=>BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(at),BitConverter.SingleToInt32Bits(value));
Float(dropTable,0x174,1050);Float(dropTable,0x178,1000);
var drops=WorldParser.Ground(dropTable,dropTable,_=>"Devil's Eye");Check(drops.Single().Level==5&&drops[0].Slot==0&&drops[0].Position.X==1050,"exact item stride, level bits and object coordinates parsed");
var changedDrop=(byte[])dropTable.Clone();changedDrop[0x70]=0;bool rejected=false;try{WorldParser.Ground(dropTable,changedDrop,_=>"Devil's Eye");}catch(InvalidDataException){rejected=true;}Check(rejected,"torn table fails entirely rather than skipping the first Space target");
var heroTable=Table();int ho=BlessClientProfile.CharacterSize;Float(heroTable,ho+0x40c,12550);Float(heroTable,ho+0x410,13050);
Check(WorldParser.Hero(heroTable,heroTable,ho)?.X==12550,"hero world coordinates agree with tile fields");
var movingHero=(byte[])heroTable.Clone();Float(movingHero,ho+0x40c,12551);Check(WorldParser.Hero(heroTable,movingHero,ho) is null,"changing hero position suppresses pickup");
Check(WorldParser.Hero(heroTable,movingHero,ho,false)?.X==12551,"moving character remains visible on minimap without allowing pickup");
var animationHero=(byte[])heroTable.Clone();Float(animationHero,ho+0x414,80);Check(WorldParser.Hero(heroTable,animationHero,ho)?.Z==80,"stationary attack height animation does not incorrectly block pickup");
Check(new WorldPoint(100,200,0).HorizontalDistance(new WorldPoint(100,200,80))==0&&new WorldPoint(100,200,0).Distance(new WorldPoint(100,200,80))==80,"horizontal stationarity does not weaken the native XYZ loot-distance gate");
var mouse=new byte[8];BinaryPrimitives.WriteInt32LittleEndian(mouse,100);BinaryPrimitives.WriteInt32LittleEndian(mouse.AsSpan(4),200);Check(WorldParser.SpaceMouseArea(mouse),"pointer inside common playable rectangle allows pickup");
BinaryPrimitives.WriteInt32LittleEndian(mouse,260);Check(!WorldParser.SpaceMouseArea(mouse),"open-panel boundary suppresses Space rather than sending ineffective input");
BinaryPrimitives.WriteInt32LittleEndian(mouse,100);BinaryPrimitives.WriteInt32LittleEndian(mouse.AsSpan(4),429);Check(!WorldParser.SpaceMouseArea(mouse),"bottom HUD boundary suppresses Space");
BinaryPrimitives.WriteInt32LittleEndian(mouse,-1);Check(!WorldParser.SpaceMouseArea(mouse)&&!WorldParser.SpaceMouseArea(new byte[1]),"negative or partial mouse coordinates fail closed");
var switchedHero=(byte[])heroTable.Clone();switchedHero[ho+BlessClientProfile.Key]++;Check(WorldParser.Hero(heroTable,switchedHero,ho,false) is null,"character identity change cannot retain previous minimap position");
var walls=new byte[WorldParser.TerrainSize];walls[0]=4;walls[2]=1;var flags=WorldParser.TerrainFlags(walls,walls);Check(flags is not null&&flags[0]==4&&flags[1]==1,"loaded terrain collision and safe-zone flags retained");
var invalidWalls=(byte[])walls.Clone();invalidWalls[4]=128;Check(WorldParser.TerrainFlags(walls,invalidWalls) is null&&WorldParser.TerrainFlags(invalidWalls,invalidWalls) is null,"torn or invalid terrain never renders as verified geometry");

Check(PickupViewport.WidthFor(new HashSet<int>())==640&&PickupViewport.WidthFor(new HashSet<int>{13})==450&&PickupViewport.WidthFor(new HashSet<int>{13,16})==260&&PickupViewport.WidthFor(new HashSet<int>{27})==260,"native viewport follows panels instead of always limiting input to 260 pixels");
Check(PickupViewport.WidthFor(new HashSet<int>{16,69})==260&&PickupViewport.WidthFor(new HashSet<int>{16,11})==260&&PickupViewport.WidthFor(new HashSet<int>{14})==640,"viewport combinations reproduce the native paired-panel rules");
var ui=new Dictionary<uint,byte[]>();uint manager=0x10000,uiHead=0x11000,uiNode=0x12000,widget=0x13000,vt=0x14000;
void UiPtr(uint at,uint value){var bytes=new byte[4];BinaryPrimitives.WriteUInt32LittleEndian(bytes,value);ui[at]=bytes;}
UiPtr(WorldParser.UiRoot,manager);UiPtr(manager+0xc,uiHead);ui[uiHead]=Header(uiNode);var node=new byte[24];BinaryPrimitives.WriteUInt32LittleEndian(node,uiHead);BinaryPrimitives.WriteUInt32LittleEndian(node.AsSpan(8),uiHead);BinaryPrimitives.WriteInt32LittleEndian(node.AsSpan(0x10),13);BinaryPrimitives.WriteUInt32LittleEndian(node.AsSpan(0x14),widget);ui[uiNode]=node;UiPtr(widget,vt);UiPtr(vt+0x18,0x004ba940);ui[widget+8]=new byte[]{0};ui[0x004ba940]=new byte[]{0x8a,0x41,8,0xc3,0,0,0,0};var uiMouse=new byte[8];BinaryPrimitives.WriteInt32LittleEndian(uiMouse,500);BinaryPrimitives.WriteInt32LittleEndian(uiMouse.AsSpan(4),200);ui[0x08b1eaf0]=uiMouse;
byte[] UiRead(uint address,int size)=>ui[address].AsSpan(0,size).ToArray();
Check(PickupViewport.Read(UiRead) is {Width:640,Verified:true,AllowsSpace:true},"exact UI tree and visible getter allow center-screen Space with panels closed");ui[widget+8][0]=1;
Check(PickupViewport.Read(UiRead) is {Width:450,Verified:true,AllowsSpace:false},"open inventory clips the same center-screen pointer");ui[0x004ba940][0]=0x90;
Check(PickupViewport.Read(UiRead) is {Width:260,Verified:false,AllowsSpace:false},"unsupported visibility getter falls back conservatively");
var equipmentBytes=new byte[EquipmentParser.ItemSize*12];for(int i=0;i<12;i++)BinaryPrimitives.WriteInt16LittleEndian(equipmentBytes.AsSpan(i*EquipmentParser.ItemSize),-1);
void Word(byte[] bytes,int at,int value)=>BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(at),(ushort)value);
Word(equipmentBytes,0,19);BinaryPrimitives.WriteInt32LittleEndian(equipmentBytes.AsSpan(2),13<<3|4|128);equipmentBytes[0x16]=80;equipmentBytes[0x17]=3;equipmentBytes[0x18]=5;equipmentBytes[0x13]=30;Word(equipmentBytes,9,120);Word(equipmentBytes,11,180);Word(equipmentBytes,0x19,600);Word(equipmentBytes,0x1b,200);Word(equipmentBytes,0x23,150);equipmentBytes[0x25]=1;equipmentBytes[0x26]=90;Word(equipmentBytes,0x2e,10);Word(equipmentBytes,0x45,3);Word(equipmentBytes,0x47,9);equipmentBytes[0x49]=1;equipmentBytes[0x4f]=2;equipmentBytes[0x4a]=10;equipmentBytes[0x4b]=60;
var equipped=EquipmentParser.Items(equipmentBytes,equipmentBytes,_=>"Test sword");var sword=equipped.Single();
Check(sword is {Slot:0,Level:13,Durability:80,Excellent:3,AncientVersion:1,AncientStatOption:1,Luck:true,Skill:true,Speed:30,DamageMin:120,DamageMax:180}&&sword.Requirements["strength"]==600&&sword.RequiredLevel==150,"exact equipment stride, grade, options, derived weapon fields and requirements decode");
Check(sword.HarmonyOption==3&&sword.HarmonyLevel==9&&sword.Option380&&sword.Sockets.SequenceEqual(new[]{10,60})&&sword.Options.Single()==new EquipmentOption(90,10),"Harmony, 380, packed sockets and item-special amounts remain distinct");
var tornEquipment=(byte[])equipmentBytes.Clone();tornEquipment[0x45]++;bool gearRejected=false;try{EquipmentParser.Items(equipmentBytes,tornEquipment,_=>"Sword");}catch(InvalidDataException){gearRejected=true;}Check(gearRejected,"changing Harmony metadata rejects a mixed equipment sample");
var extra=new byte[14];Word(extra,0,30);Word(extra,2,20);Word(extra,4,10);Word(extra,6,40);Word(extra,12,50);Word(extra,8,999);
var added=EquipmentParser.AddedStats(extra,extra);Check(added["strength"]==30&&added["energy"]==40&&added["command"]==50&&added.Count==5,"added stats exclude separate resource bonus fields");
var ancientTable=new byte[EquipmentParser.AncientSize];BinaryPrimitives.WriteUInt32LittleEndian(ancientTable,0x008a4c5c);ancientTable[4+19*4]=2;int setAt=0x8004+2*0x6d;Encoding.ASCII.GetBytes("Vicious").CopyTo(ancientTable,setAt);ancientTable[setAt+0x5c]=5;ancientTable[0x9be0]=2;ancientTable[0x9be4]=20;ancientTable[0x9be7]=21;BinaryPrimitives.WriteInt32LittleEndian(ancientTable.AsSpan(0x9c24),15);BinaryPrimitives.WriteInt32LittleEndian(ancientTable.AsSpan(0x9c2c),5);
var ancient=EquipmentParser.Ancients(equipped,ancientTable,ancientTable);Check(ancient.Sets.Single() is {Name:"Vicious",EquippedPieces:1,FullAt:4}&&ancient.Options.SequenceEqual(new[]{new EquipmentOption(20,15),new EquipmentOption(21,5)}),"loaded set names and native current-option rows preserve double/ignore contributions");
var changedAncient=(byte[])ancientTable.Clone();changedAncient[0x9c24]++;bool ancientRejected=false;try{EquipmentParser.Ancients(equipped,ancientTable,changedAncient);}catch(InvalidDataException){ancientRejected=true;}Check(ancientRejected,"changing ancient amount cannot combine with previous equipment effects");

var buffCharacter=Table();Word(buffCharacter,ho+BlessClientProfile.Key,20);BinaryPrimitives.WriteUInt32LittleEndian(buffCharacter.AsSpan(ho+0x4f8),head);BinaryPrimitives.WriteInt32LittleEndian(buffCharacter.AsSpan(ho+0x4fc),1);
var buffMemory=new Dictionary<uint,byte[]>();var buffHead=new byte[20];BinaryPrimitives.WriteUInt32LittleEndian(buffHead.AsSpan(4),root);buffHead[0xd]=1;buffMemory[head]=buffHead;
var buffNode=new byte[20];BinaryPrimitives.WriteUInt32LittleEndian(buffNode,head);BinaryPrimitives.WriteUInt32LittleEndian(buffNode.AsSpan(8),head);BinaryPrimitives.WriteInt32LittleEndian(buffNode.AsSpan(0x10),129);buffMemory[root]=buffNode;
byte[] BuffRead(uint address,int size)=>buffMemory[address].AsSpan(0,size).ToArray();var buffs=ActiveBuffParser.Read(buffCharacter,buffCharacter,ho,BuffRead);
Check(buffs.SetEquals(new[]{129})&&ActiveBuffParser.SourceIds["guild"]==132&&ActiveBuffParser.SourceIds["set"]==131,"native buff tree distinguishes current Power membership from cached Guild/Set values");
buffNode[0x10]=132;Check(ActiveBuffParser.Read(buffCharacter,buffCharacter,ho,BuffRead).Contains(132),"buff membership refresh changes the automatic source");
var buffChanged=(byte[])buffCharacter.Clone();buffChanged[ho+0x4fc]=2;bool buffRejected=false;try{ActiveBuffParser.Read(buffCharacter,buffChanged,ho,BuffRead);}catch(InvalidDataException){buffRejected=true;}Check(buffRejected,"torn buff count cannot claim inactive or active sources");
BinaryPrimitives.WriteUInt32LittleEndian(buffNode,root);bool cycleRejected=false;try{ActiveBuffParser.Read(buffCharacter,buffCharacter,ho,BuffRead);}catch(InvalidDataException){cycleRejected=true;}Check(cycleRejected,"cyclic buff tree fails without claiming verified activity");
var serverMemory=new Dictionary<uint,byte[]>();int group=4;var groupBytes=new byte[4];BinaryPrimitives.WriteInt32LittleEndian(groupBytes,group);serverMemory[ServerParser.SelectedGroup]=groupBytes;var indexBytes=new byte[4];BinaryPrimitives.WriteInt32LittleEndian(indexBytes,1);serverMemory[ServerParser.SelectedIndex]=indexBytes;var realmBytes=new byte[32];Encoding.ASCII.GetBytes("Asgard").CopyTo(realmBytes,0);serverMemory[ServerParser.Names+(uint)(group*0x21e)]=realmBytes;
byte[] ServerRead(uint address,int size)=>serverMemory[address].AsSpan(0,size).ToArray();
Check(ServerParser.Read(ServerRead) is {Key:"main",Label:"Main",Realm:"Asgard"},"exact selected realm and one-based index identify Asgard Main");
BinaryPrimitives.WriteInt32LittleEndian(indexBytes,2);Check(ServerParser.Read(ServerRead)?.Key=="sub1","selected second server stays separate as Sub1");
BinaryPrimitives.WriteInt32LittleEndian(indexBytes,3);Check(ServerParser.Read(ServerRead)?.Key=="sub2","selected third server stays separate as Sub2");
realmBytes.AsSpan().Clear();Encoding.ASCII.GetBytes("Other realm").CopyTo(realmBytes,0);Check(ServerParser.Read(ServerRead)?.Key is null,"another realm cannot be guessed as Asgard");
BinaryPrimitives.WriteInt32LittleEndian(indexBytes,0);Check(ServerParser.Read(ServerRead) is null,"disconnected or invalid server index cannot assign a timer");
Check(BlessMapNames.Resolve(125,ServerRead)=="Colosseum"&&BlessMapNames.Resolve(90,ServerRead)=="Blood Castle 7.1"&&BlessMapNames.Resolve(95,ServerRead)=="Devil Square 6.1","custom/event map variants use the actual executable lookup labels");
var toneBytes=new[]{"chime","bell","beep","pulse"}.Select(AlertTones.Create).ToArray();Check(toneBytes.All(t=>Encoding.ASCII.GetString(t,0,4)=="RIFF"&&BinaryPrimitives.ReadInt32LittleEndian(t.AsSpan(4))==t.Length-8)&&toneBytes.Select(t=>Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(t))).Distinct().Count()==4,"four built-in alert tones have valid distinct PCM content");
var opponentTable=Table(slot:0,kind:1,name:"Unknown");opponentTable[BlessClientProfile.Kind]=1;Word(opponentTable,BlessClientProfile.Key,400);BinaryPrimitives.WriteUInt32LittleEndian(opponentTable.AsSpan(0x8c),12345);BinaryPrimitives.WriteUInt32LittleEndian(opponentTable.AsSpan(0x90),700);
var opponent=OpponentParser.Read(opponentTable,opponentTable,ho).Single();Check(opponent.ReceivedName=="Unknown"&&opponent.Resource8c==12345&&opponent.Resource90==700,"opponent report preserves received Unknown and raw HP/mana fields without inventing identity or SD");
var tornOpponent=(byte[])opponentTable.Clone();tornOpponent[BlessClientProfile.Name]=(byte)'X';tornOpponent[0x8c]++;Check(OpponentParser.Read(opponentTable,tornOpponent,ho).Single() is {ReceivedName:null,Resource8c:null},"changing opponent name and resource fields are omitted from diagnostics");
Check(OpponentParser.Read(opponentTable,opponentTable,0).Count==0,"opponent diagnostics excludes the observed hero");
Directory.CreateDirectory("artifacts");File.WriteAllText("artifacts/valuable-filter-ids.json",JsonSerializer.Serialize(ValuableItems.Ids.Order()));
Console.WriteLine($"{checks}/{checks} native model checks passed. Windows process reads and Space input remain untested here.");

PickupDecision LegacyPolicyComparison(PickupOptions p,WorldPoint? h,IReadOnlyList<GroundDrop> d,bool f,bool s,bool ignoredBuiltin,bool c,bool b,bool k)=>PickupEngine.Plan(p,h,d,f,s,c,b,k).Decision;
