using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

namespace MuTimer;

public static class BlessMapNames
{
    // Mirrors the installed client's map-name lookup, including its localized text tree.
    public static string? Resolve(int map, Func<uint, int, byte[]> read)
    {
        // Dungeon's native map ID is 1 (World2). Use its catalogue identity even
        // when the client's localized text tree is temporarily unreadable.
        if (map == 1) return "Dungeon";
        if (BlessClientProfile.LiteralMaps.TryGetValue(map, out var literal)) return literal;
        if (!BlessClientProfile.MapTextIds.TryGetValue(map, out int key))
        {
            if (map is < 0 or > 127) return null;
            key = map + 30;
        }
        uint head = BlessMemoryParser.UInt32(read(BlessClientProfile.TextTree, 4), 0);
        if (!ValidPointer(head)) return null;
        uint node = BlessMemoryParser.UInt32(read(head, 12), 4);
        var visited = new HashSet<uint>();
        for (int depth = 0; depth < 64 && node != head; depth++)
        {
            if (!ValidPointer(node) || !visited.Add(node)) return null;
            var bytes = read(node, 0x2c);
            if (bytes[0xd] != 0) return null;
            int nodeKey = BlessMemoryParser.Int32(bytes, 0x10);
            if (nodeKey != key) { node = BlessMemoryParser.UInt32(bytes, nodeKey > key ? 0 : 8); continue; }
            int length = BlessMemoryParser.Int32(bytes, 0x24), capacity = BlessMemoryParser.Int32(bytes, 0x28);
            if (length is < 1 or > 80 || capacity < length || capacity > 1048576) return null;
            if (capacity < 16) return BlessMemoryParser.AsciiName(bytes.AsSpan(0x14, length));
            uint pointer = BlessMemoryParser.UInt32(bytes, 0x14);
            return ValidPointer(pointer) ? BlessMemoryParser.AsciiName(read(pointer, length)) : null;
        }
        return null;
    }
    public static bool ValidPointer(uint pointer) => pointer >= 0x10000 && pointer < 0x7fff0000;
}

public sealed class BlessProcessClient : IDisposable
{
    private readonly Action<object> publish;
    private SafeProcessHandle? handle;
    private readonly BlessObservationTracker tracker = new();
    private readonly byte[] first = new byte[BlessClientProfile.TableSize], second = new byte[BlessClientProfile.TableSize];
    private readonly Dictionary<int, string> mapNames = new();
    private readonly PublicNoticeTracker noticeTracker = new();
    private readonly CombatPointTracker combatTracker = new();
    private readonly Func<int> combatSelection;
    private readonly Func<PickupOptions> pickupOptions;
    private readonly StationaryPickup pickup = new();
    private readonly PickupEngine pickupSession=new();
    private readonly HeroDeathObserver heroDeaths=new();
    private Task<PickupPulse>? inputPulse;
    private PickupOptions? pulsePolicy;
    private object? pulseItem;
    private string? pulseItemName;
    private GroundDrop? pulseDrop;
    private PickupPlan? pickupPlan;
    private bool? builtinPickerEnabled;
    private readonly Dictionary<int,string> itemNames=new();
    private long lastWorld,lastLoot,stationarySince,lastTerrain,terrainSince;
    private List<GroundDrop> cachedDrops=new();
    private bool cachedLootReadable;
    private PickupDecision cachedDecision=new("off");
    private byte[]? publishedTerrain;
    private string? publishedContext;
    private WorldPoint? lastPosition;
    private string? terrainContext;
    private byte[]? terrainFlags;
    private bool pickupFaulted;
    private object? pickupAttempt;
    private string? pickupReadError;
    private PickupViewport? pickupViewport;
    public BlessProcessClient(Action<object> publish, Func<int>? combatSelection = null,Func<PickupOptions>? pickupOptions=null) { this.publish = publish; this.combatSelection = combatSelection ?? (() => -2);this.pickupOptions=pickupOptions??(()=>new(false,new HashSet<string>())); }

    public static object[] Discover()
    {
        if (!OperatingSystem.IsWindows()) return Array.Empty<object>();
        var result = new List<object>();
        foreach (var process in Process.GetProcessesByName("Main").OrderBy(item => item.Id))
        {
            using (process)
            {
                try
                {
                    using var query = OpenProcess(0x1000, false, process.Id);
                    if (query.IsInvalid) { result.Add(new { pid = process.Id, label = $"Main.exe · PID {process.Id} · access denied", supported = false }); continue; }
                    string path = ImagePath(query);
                    bool supported = HashMatches(path);
                    result.Add(new { pid = process.Id, label = $"Main.exe · PID {process.Id} · {(supported ? "supported build" : "different build")}", supported });
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException or Win32Exception or InvalidOperationException)
                { result.Add(new { pid = process.Id, label = $"Main.exe · PID {process.Id} · unavailable", supported = false }); }
            }
        }
        return result.ToArray();
    }
    public async Task RunAsync(int pid, CancellationToken cancellation)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Game observation requires Windows.");
        // VM_READ and QUERY_LIMITED_INFORMATION only: no write, injection or debugger access.
        handle = OpenProcess(0x1010, false, pid);
        if (handle.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error(), "Windows denied read access to the game. Check whether the game runs under a different Windows account or elevation level.");
        string path = ImagePath(handle);
        if (!Path.GetFileName(path).Equals("Main.exe", StringComparison.OrdinalIgnoreCase) || !HashMatches(path))
            throw new InvalidDataException("This Main.exe does not match the analyzed build. Update the client profile before connecting; no offsets were tried.");
        publish(new{type="clientFiles",folder=Path.GetDirectoryName(path)});
        // The supplied PE has relocations stripped and a fixed image base. Verify loaded code as well.
        var dos = Read(BlessClientProfile.ImageBase, 64);
        int peOffset = BlessMemoryParser.Int32(dos, 0x3c);
        if (dos[0] != 'M' || dos[1] != 'Z' || peOffset is < 64 or > 1048576) throw new InvalidDataException("Unsupported loaded image.");
        var pe = Read(BlessClientProfile.ImageBase + (uint)peOffset, 88);
        if (BlessMemoryParser.UInt32(pe, 0) != 0x4550 || BinaryPrimitives.ReadUInt16LittleEndian(pe.AsSpan(4, 2)) != 0x14c ||
            BinaryPrimitives.ReadUInt16LittleEndian(pe.AsSpan(24, 2)) != 0x10b || BlessMemoryParser.UInt32(pe, 52) != BlessClientProfile.ImageBase ||
            BlessMemoryParser.UInt32(pe, 80) != 0x08858000) throw new InvalidDataException("Loaded client layout does not match the profile.");
        var proof = Convert.FromHexString("0fb64b030fb64304c1e10803c851e8ee86040069f870050000b800010000033d60287c07c747340000803f");
        if (!Read(0x00651b4f, proof.Length).AsSpan().SequenceEqual(proof)) throw new InvalidDataException("Loaded death-handler code differs from the analyzed executable. Observations stopped.");
        publish(new { type = "clientStatus", status = "connected", message = $"Watching Main.exe · PID {pid} · waiting for a world session" });
        long lastStatus = 0, lastPlayerPublish = 0; int deathCount = 0;
        var noticeParser = PublicNoticeParser.FromCatalogue(Path.Combine(AppContext.BaseDirectory, "Web", "boss-catalogue.json"));
        var noticeSession = Guid.NewGuid().ToString("N"); long noticeSequence = 0;
        try{
        while (!cancellation.IsCancellationRequested)
        {
            var clock = Stopwatch.GetTimestamp();
            var globals = ReadGlobals();
            ServerObservation? selectedServer=null;try{selectedServer=ServerParser.Read(Read);}catch(Exception e)when(e is Win32Exception or InvalidDataException){}
            var monsters = new List<MonsterObservation>(); string? mapName = null; bool worldSession = false;
            if (globals.Scene == BlessClientProfile.WorldScene && BlessMapNames.ValidPointer(globals.Table) && globals.Hero >= globals.Table &&
                globals.Hero < globals.Table + BlessClientProfile.TableSize && (globals.Hero - globals.Table) % BlessClientProfile.CharacterSize == 0)
            {
                ReadInto(globals.Table, first); ReadInto(globals.Table, second);
                // Reject transitions across map/scene changes or pointer replacement while sampling.
                var after = ReadGlobals();
                int heroOffset = checked((int)(globals.Hero - globals.Table));
                if (globals == after && first[heroOffset + BlessClientProfile.Live] == 1 && second[heroOffset + BlessClientProfile.Live] == 1)
                {
                    worldSession = true;
                    if (!mapNames.TryGetValue(globals.Map, out mapName))
                    {
                        mapName = BlessMapNames.Resolve(globals.Map, Read);
                        if(mapName!=BlessMapNames.Resolve(globals.Map,Read))mapName=null;
                        if (mapName is not null) mapNames[globals.Map] = mapName;
                    }
                    monsters = BlessMemoryParser.ParseStable(first, second);
                }
            }
            bool activeView = ActiveView(pid);
            long tick = (long)(Stopwatch.GetTimestamp() * (1000.0 / Stopwatch.Frequency));
            // Include the hero's object key so a same-map character change invalidates the baseline.
            ulong session = !worldSession ? 0 : (ulong)globals.Hero << 16;
            if(session!=0&&selectedServer is not null)session|=(ulong)(1+selectedServer.Group*20+selectedServer.Index)<<48;
            if (session != 0) session |= BinaryPrimitives.ReadUInt16LittleEndian(second.AsSpan(checked((int)(globals.Hero - globals.Table)) + BlessClientProfile.Key, 2));
            PlayerObservation? player = null; ObservedStats? stats = null; BonusSnapshot? bonuses = null; IReadOnlySet<int>? activeBuffs=null;EquipmentSnapshot? equipment=null;string? equipmentError=null;string? playerError=null; var publicNotices = new List<string>();
            var points = new List<DamagePoint>(); var targets = new List<CombatTarget>(); bool pointsReady=false;
            if (session != 0)
            {
                try
                {
                    uint attributes = BlessMemoryParser.UInt32(Read(ClientExtraParser.AttributesPointer, 4), 0);
                    if (BlessMapNames.ValidPointer(attributes)) {
                        player = ClientExtraParser.Player(Read(attributes + 0xb, 17), Read(attributes + 0xb, 17));
                        stats = CombatParser.Stats(Read(attributes + 0x1c, 64), Read(attributes + 0x1c, 64));
                        if(player is null)playerError="Class/level/XP sample changed or is invalid.";else if(stats is null)playerError="Attribute/resource sample changed or is uninitialized.";
                        if (attributes != BlessMemoryParser.UInt32(Read(ClientExtraParser.AttributesPointer,4),0)) { player=null;stats=null;playerError="Attribute pointer changed during the sample."; }
                    }
                    if(tick-lastPlayerPublish>=1000){try{activeBuffs=ActiveBuffParser.Read(first,second,checked((int)(globals.Hero-globals.Table)),Read);}catch(Exception e)when(e is Win32Exception or InvalidDataException){}}
                    if(player is not null&&tick-lastPlayerPublish>=1000){try{equipment=EquipmentParser.Read(Read,attributes);}catch(Exception e)when(e is Win32Exception or InvalidDataException){equipmentError=e.Message;}}
                    if (player is not null && BlessMapNames.ValidPointer(attributes))
                    {
                        try
                        {
                            uint root = BlessMemoryParser.UInt32(Read(BonusParser.RootPointer, 4), 0);
                            if (BlessMapNames.ValidPointer(root))
                            {
                                uint buffer = BlessMemoryParser.UInt32(Read(root + 0x14, 4), 0);
                                if (BlessMapNames.ValidPointer(buffer))
                                {
                                    bonuses = BonusParser.Parse(Read(buffer,BonusParser.Size),Read(buffer,BonusParser.Size),Read(attributes + 0x78,14),Read(attributes + 0x78,14),player.ClassId);
                                    if (root != BlessMemoryParser.UInt32(Read(BonusParser.RootPointer,4),0) || buffer != BlessMemoryParser.UInt32(Read(root + 0x14,4),0) || attributes != BlessMemoryParser.UInt32(Read(ClientExtraParser.AttributesPointer,4),0)) bonuses = null;
                                }
                            }
                        }
                        catch (Exception error) when (error is Win32Exception or InvalidDataException) { }
                    }
                    int count = BlessMemoryParser.Int32(Read(ClientExtraParser.NoticeCount, 4), 0);
                    uint deadline = BlessMemoryParser.UInt32(Read(ClientExtraParser.NoticeDeadline, 4), 0);
                    int remaining = unchecked((int)(deadline - GetTickCount()));
                    if (count is > 0 and <= 6 && remaining is > 0 and <= 10000)
                    {
                        var a = Read(ClientExtraParser.NoticeArray, 6 * ClientExtraParser.NoticeStride);
                        var b = Read(ClientExtraParser.NoticeArray, a.Length);
                        if (count == BlessMemoryParser.Int32(Read(ClientExtraParser.NoticeCount, 4), 0)) publicNotices = ClientExtraParser.PublicNotices(a, b, count);
                    }
                }
                catch (Exception error) when (error is Win32Exception or InvalidDataException) { playerError=error.Message; }
                try { points = CombatParser.Points(Read(CombatParser.PointsAddress,CombatParser.PointsSize),Read(CombatParser.PointsAddress,CombatParser.PointsSize)); targets=CombatParser.Targets(monsters,first,second); pointsReady=true; }
                catch (Exception error) when (error is Win32Exception or InvalidDataException) { }
            }
            var sampledGlobals = ReadGlobals();
            if (globals != sampledGlobals) { player = null; stats = null; bonuses = null;equipment=null;activeBuffs=null; publicNotices.Clear(); targets.Clear(); points.Clear(); session = 0; pointsReady=false; }
            int selection=combatSelection();
            var gameTarget=session==0?null:CombatParser.CurrentTarget(first,second,checked((int)(globals.Hero-globals.Table)),monsters,targets);
            CombatTarget? focused=selection>=0?targets.FirstOrDefault(item=>item.Id==selection):gameTarget;
            string combatSession=noticeSession+":"+session.ToString("X16")+":"+globals.Map;
            bool combatActive=pointsReady&&session!=0;
            var hits=combatTracker.ObserveAll(combatActive?combatSession:null,targets,points,tick);
            long observedAt=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            CharacterRender? rendered=null;int renderOffset=session==0?-1:checked((int)(globals.Hero-globals.Table));
            if(renderOffset>=0){try{rendered=RenderModelParser.Read(first.AsSpan(renderOffset,BlessClientProfile.CharacterSize),second.AsSpan(renderOffset,BlessClientProfile.CharacterSize),Read);}catch(Exception e)when(e is Win32Exception or InvalidDataException){}if(heroDeaths.Observe(combatSession,first.AsSpan(renderOffset,BlessClientProfile.CharacterSize),second.AsSpan(renderOffset,BlessClientProfile.CharacterSize)))publish(new{type="playerDeathUnclassified",at=observedAt,map=mapName,x=BlessMemoryParser.Int32(second,renderOffset+BlessClientProfile.TileX),y=BlessMemoryParser.Int32(second,renderOffset+BlessClientProfile.TileY),pvp_confirmed=false});}else heroDeaths.Observe(null,ReadOnlySpan<byte>.Empty,ReadOnlySpan<byte>.Empty);
            if(rendered is not null)publish(new{type="characterPose",session=session.ToString("X16"),at=observedAt,action=rendered.action,frame=rendered.frame});
            // Establish context before hits. Capture all nearby mobs regardless of the chosen view.
            if(tick-lastPlayerPublish>=1000||hits.Count>0)
                publish(new {type="combatSnapshot",session=combatSession,map=globals.Map,at=observedAt,target=combatActive?new {id=-2,type=-2,name="Nearby mobs"}:null,
                    current_target=focused is null?null:new {id=focused.Id,type=focused.Type,name=focused.Name},targets=targets.Take(100).Select(item=>new {id=item.Id,type=item.Type,name=item.Name}),readable=pointsReady,world_active=session!=0});
            if(hits.Count>0)publish(new {type="targetDamage",session=combatSession,target_id=-2,target_type=-2,at=observedAt,samples=hits.Select(hit=>new {damage=hit.Damage,kind=hit.Kind,double_visual=hit.DoubleVisual,compact=hit.Compact,mob_id=hit.TargetId,mob_type=hit.TargetType,mob_name=hit.TargetName})});
            if (tick - lastPlayerPublish >= 1000)
            {
                publish(new { type = "playerObservation", player = player is null ? null : new { nickname = BlessMemoryParser.HeroNickname(first,second,checked((int)(globals.Hero-globals.Table))), class_id = player.ClassId, render_model=rendered?.Wire(), level = player.Level, xp = player.Experience,
                    next_xp = player.NextExperience, session = session.ToString("X16"), equipment=equipment?.Wire(),equipment_error=equipmentError,active_buffs=activeBuffs?.Order().ToArray(),bonuses = bonuses is null ? null : new { sources=bonuses.Sources.Select(source=>new {id=source.Id,name=source.Name,values=source.Values,active=activeBuffs is not null&&ActiveBuffParser.SourceIds.TryGetValue(source.Id,out int buffId)&&activeBuffs.Contains(buffId),active_verified=activeBuffs is not null}),attack_speed=bonuses.AttackSpeed,magic_speed=bonuses.MagicSpeed,active_verified=activeBuffs is not null }, stats=stats is null?null:new {strength=stats.Strength,agility=stats.Agility,vitality=stats.Vitality,energy=stats.Energy,command=stats.Command,max_hp=stats.MaxHp,max_mana=stats.MaxMana,max_ag=stats.MaxAg} }, player_error=playerError, world_active = session != 0, server=selectedServer?.Wire(),map = globals.Map, map_name = mapName, at = observedAt });
                publish(new {type="opponentObservation",session=noticeSession+":"+session.ToString("X16"),world_active=session!=0,server=selectedServer?.Wire(),map=globals.Map,map_name=mapName,at=observedAt,players=session==0?Array.Empty<object>():OpponentParser.Read(first,second,checked((int)(globals.Hero-globals.Table)),type=>{if(itemNames.TryGetValue(type,out var cached))return cached;try{var name=WorldParser.Name(type,Read);if(name is not null)itemNames[type]=name;return name;}catch(Exception e)when(e is Win32Exception or InvalidDataException){return null;}}).Select(item=>item.Wire(OpponentObservation.Distance(item,WorldParser.Hero(first,second,checked((int)(globals.Hero-globals.Table)),false)))).ToArray(),capabilities=new{names=true,position=true,opponent_class=true,opponent_level=false,equipment=false,equipment_visuals=true,attacker_damage=false},sd_verified=false,resource_freshness_verified=false});
                lastPlayerPublish = tick;
            }
            foreach (string text in noticeTracker.Observe(session == 0 ? null : session.ToString("X16"), publicNotices, tick))
            {
                var fact = noticeParser.Parse(text); if (fact is null) continue;
                publish(new { type = "publicNotice", id = "notice:" + noticeSession + ":" + ++noticeSequence, kind = fact.Kind, name = fact.Name, map = fact.Map,
                    phase = fact.Phase, server=selectedServer?.Wire(),at = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() });
            }
            var batch = tracker.Observe(globals.Scene, globals.Map, mapName, session, activeView, monsters, tick, DateTimeOffset.UtcNow);
            deathCount += batch.DeathCount;
            if (batch.Events.Count != 0) publish(new { type = "clientEvents",server=selectedServer?.Wire(), payload = new { events = batch.Events } });
            publish(new { type = "clientSnapshot",server=selectedServer?.Wire(), payload = batch.Snapshot });
            if(tick-lastWorld>=100)
            {
                await ObserveWorld(pid,globals,session,mapName,monsters,activeView,tick,selectedServer,cancellation);
                lastWorld=tick;
            }
            if (tick - lastStatus >= 2000)
            {
                publish(new { type = "clientStatus", status = "connected", message = mapName is null ? "Waiting for a readable world session · no kills inferred" :
                    $"{mapName} · {selectedServer?.Realm} {selectedServer?.Label} · {monsters.Count} nearby monsters · {deathCount} death transitions observed · local view coverage" });
                lastStatus = tick;
            }
            var elapsed = Stopwatch.GetElapsedTime(clock);
            await Task.Delay(elapsed < TimeSpan.FromMilliseconds(100) ? TimeSpan.FromMilliseconds(100) - elapsed : TimeSpan.FromMilliseconds(1), cancellation);
        }
        }finally{
            // Await key release before the process handle can be disposed.
            if(inputPulse is not null){try{await inputPulse;}catch(OperationCanceledException)when(cancellation.IsCancellationRequested){}catch(Exception e){publish(new{type="pickupFailure",message="Pickup stopped: "+e.Message});}inputPulse=null;}
        }
    }
    private Task ObserveWorld(int pid,(uint Table,uint Hero,int Map,int Scene) globals,ulong session,string? mapName,IReadOnlyList<MonsterObservation> monsters,bool active,long tick,ServerObservation? server,CancellationToken token)
    {
        if(inputPulse?.IsCompleted==true){
            try{var pulse=inputPulse.GetAwaiter().GetResult();if(pulse.Sent){pickupSession.Attempt(pulse,tick,DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),pulsePolicy!,pulseItemName,pulseDrop);pickupAttempt=new{time=DateTimeOffset.UtcNow.ToString("O"),item=pulseItem,windows_accepted=true,key_observed=pulse.KeyObserved,request_observed=pulse.RequestObserved};cachedDecision=new(pulse.RequestObserved?"request-observed":pulse.KeyObserved?"requested":"key-not-seen");}}
            catch(OperationCanceledException)when(token.IsCancellationRequested){}
            catch(Exception e){pickupSession.InputFailure(e.Message,DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());pickupFaulted=true;publish(new{type="pickupFailure",message="Pickup stopped: "+e.Message});}
            inputPulse=null;
        }
        string? context=session==0?null:$"{session}:{globals.Map}";
        if(context!=terrainContext){terrainContext=context;terrainFlags=null;terrainSince=tick;lastTerrain=0;lastPosition=null;stationarySince=tick;itemNames.Clear();cachedDrops.Clear();cachedLootReadable=false;cachedDecision=new("off");lastLoot=0;pickupAttempt=null;pickupReadError=null;pickupViewport=null;pickupPlan=null;pickupSession.Reset(false);}
        WorldPoint? hero=session==0?null:WorldParser.Hero(first,second,checked((int)(globals.Hero-globals.Table)),false);
        bool stableHorizontal=session!=0&&WorldParser.Hero(first,second,checked((int)(globals.Hero-globals.Table))) is not null;
        if(!stableHorizontal||hero is null||lastPosition is null||hero.HorizontalDistance(lastPosition)>1)stationarySince=tick;
        lastPosition=hero;
        if(session!=0&&tick-terrainSince>=800&&tick-lastTerrain>=1000)
        {
            try {lastTerrain=tick;var a=Read(WorldParser.Terrain,WorldParser.TerrainSize);var b=Read(WorldParser.Terrain,WorldParser.TerrainSize);var flags=WorldParser.TerrainFlags(a,b);if(globals==ReadGlobals()&&flags is not null&&(terrainFlags is null||!flags.AsSpan().SequenceEqual(terrainFlags)))terrainFlags=flags;}
            catch(Exception e)when(e is Win32Exception or InvalidDataException){}
        }
        var drops=cachedDrops;bool readable=cachedLootReadable;
        PickupOptions options=pickupOptions();if(!options.Armed)pickupFaulted=false;
        var decision=options.Armed?cachedDecision:new PickupDecision("off");
        if(tick-lastLoot>=Math.Min(400,options.IntervalMs))
        {
            lastLoot=tick;pickupPlan=null;pickupReadError=null;drops=new List<GroundDrop>();readable=false;decision=new(options.Armed?"unreadable":"off");
            if(hero is not null)
            {
                try {
                    string? Name(int type){if(itemNames.TryGetValue(type,out var value))return value;var name=WorldParser.Name(type,Read);if(name is not null)itemNames[type]=name;return name;}
                    drops=WorldParser.Ground(Read(WorldParser.Drops,WorldParser.DropTableSize),Read(WorldParser.Drops,WorldParser.DropTableSize),Name);
                    readable=globals==ReadGlobals();
                    if(readable)
                    {
                        try{builtinPickerEnabled=!StationaryPickup.BuiltinOff(Read);}catch(Exception e)when(e is Win32Exception or InvalidDataException){builtinPickerEnabled=null;}
                        pickupSession.Observe(drops,tick);
                        bool focused=options.Armed&&StationaryPickup.ChatFocused(Read,pid);
                        bool busy=options.Armed&&BlessMemoryParser.Int32(Read(WorldParser.PendingPickup,4),0)!=-1;
                        pickupPlan=PickupEngine.Plan(options,hero,drops,active&&(!options.Armed||StationaryPickup.Foreground(Read,pid)),stableHorizontal&&tick-stationarySince>=800,focused,busy,options.Armed&&!pickup.Pressing&&StationaryPickup.UserKeyHeld());
                        decision=pickupSession.Qualify(pickupPlan,BlessMemoryParser.Int32(Read(0x00a70f6c,4),0)!=0);
                        if(options.Armed&&active)pickupViewport=PickupViewport.Read(Read);
                        if(decision.Status=="ready"&&pickupViewport?.AllowsSpace!=true)decision=new("mouse-outside",decision.Drop);
                        if(decision.Status=="ready"&&tick<pickupSession.NextAttempt)decision=new("retry-backoff",decision.Drop);
                        if(decision.Status=="ready"&&inputPulse is not null)decision=new("input-in-flight",decision.Drop);
                        if(decision.Status=="ready"&&!pickupFaulted&&inputPulse is null&&tick>=pickupSession.NextAttempt)
                        {
                            var spaceProof=Convert.FromHexString("6a01c6406b0153ff3564287c07893d94005b08c605cfda590801e818002300a164287c07c6406b00c605cfda590800");
                            var bypassProof=Convert.FromHexString("803dcfda590800752451c704240000c03f5756e81e1d030083c40c84c00f8465");
                            if(!Read(0x00534389,spaceProof.Length).AsSpan().SequenceEqual(spaceProof)||!Read(0x00764fea,bypassProof.Length).AsSpan().SequenceEqual(bypassProof))
                            {pickupFaulted=true;publish(new {type="pickupFailure",message="Loaded pickup handler differs from the analyzed client. Pickup stopped."});decision=new("input-failed",decision.Drop);}
                            else
                            {
                            // Confirm context and settings again immediately before normal input.
                            if(globals==ReadGlobals()&&ReferenceEquals(options,pickupOptions())&&ActiveView(pid)&&!StationaryPickup.ChatFocused(Read,pid))
                            {
                                var freshHero=WorldParser.Hero(Read(globals.Hero,BlessClientProfile.CharacterSize),Read(globals.Hero,BlessClientProfile.CharacterSize),0);
                                var freshDrops=WorldParser.Ground(Read(WorldParser.Drops,WorldParser.DropTableSize),Read(WorldParser.Drops,WorldParser.DropTableSize),Name);
                                var freshDecision=PickupEngine.Plan(options,freshHero,freshDrops,ActiveView(pid),freshHero is not null&&hero.HorizontalDistance(freshHero)<=1,false,false,StationaryPickup.UserKeyHeld()).Decision;
                                if(freshDecision.Status=="ready"&&freshDecision.Drop==decision.Drop&&ReferenceEquals(options,pickupOptions())&&globals==ReadGlobals()&&!StationaryPickup.ChatFocused(Read,pid)&&BlessMemoryParser.Int32(Read(WorldParser.PendingPickup,4),0)==-1)
                                {
                                    try {
                                        pulsePolicy=options;pulseDrop=decision.Drop;pulseItem=decision.Drop?.Wire(hero);pulseItemName=decision.Drop?.Name;
                                        inputPulse=pickup.Pulse(pid,token,()=>globals==ReadGlobals()&&ReferenceEquals(options,pickupOptions())&&StationaryPickup.Foreground(Read,pid)&&!StationaryPickup.ChatFocused(Read,pid)&&StationaryPickup.MouseInWorld(Read),()=>((int)Read(0x00a70b20,1)[0],BlessMemoryParser.Int32(Read(WorldParser.PendingPickup,4),0)),decision.Drop!.Slot,()=>BlessMemoryParser.Int32(Read(WorldParser.PendingPickup,4),0)==-1&&BlessMemoryParser.Int32(Read(0x00a70f6c,4),0)==0);decision=new("input-in-flight",decision.Drop);
                                    }
                                    catch(Win32Exception e){pickupFaulted=true;publish(new {type="pickupFailure",message=e.Message});decision=new("input-failed",decision.Drop);}
                                }
                            }
                            }
                        }
                    }
                } catch(Exception e)when(e is Win32Exception or InvalidDataException) {pickupReadError=e.Message;decision=new(options.Armed?"unreadable":"off");}
            }
            if(!readable)pickupSession.InvalidateTarget();cachedDrops=drops;cachedLootReadable=readable;cachedDecision=decision;
        }
        bool coherent=globals==ReadGlobals();
        if(!coherent){hero=null;drops.Clear();readable=false;terrainFlags=null;decision=new(options.Armed?"world-change":"off");}
        bool terrainChanged=context!=publishedContext||!ReferenceEquals(terrainFlags,publishedTerrain);
        publishedContext=context;publishedTerrain=terrainFlags;
        var mapHero=session==0?null:WorldParser.Hero(first,second,checked((int)(globals.Hero-globals.Table)),false);
        if(globals!=ReadGlobals())mapHero=null;
        pickupSession.Transition(decision.Status,DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        publish(new {type="worldObservation",active=session!=0&&coherent,server=server?.Wire(),session=session.ToString("X16"),map_id=globals.Map,map_name=mapName,hero=mapHero?.TileWire(),terrain_changed=terrainChanged,terrain=terrainChanged&&terrainFlags is not null?Convert.ToBase64String(terrainFlags):null,
            monsters=monsters.Where(m=>coherent&&m.Alive&&m.HasPosition).Select(m=>new {name=m.Name,x=m.X+0.5,y=m.Y+0.5,visible=m.Visible}).ToArray(),
            drops=readable?drops.Where(d=>d.Visible).Select(d=>d.Wire(hero,options.Filters)).ToArray():Array.Empty<object>(),loot_readable=readable,
            pickup=new {status=decision.Status,item=decision.Drop?.Wire(hero),last_attempt=pickupAttempt,read_error=pickupReadError,statistics=pickupSession.Wire(tick),diagnostics=pickupPlan?.Wire(),builtin_picker_enabled=builtinPickerEnabled,confirmed_pickups=(long?)null,configured_radius=options.Radius,filters_enabled=options.UseFilters,stationary_ms=tick-stationarySince,hero_readable=hero is not null,position=hero is null?null:new {x=hero.X,y=hero.Y,z=hero.Z},viewport=pickupViewport is null?null:new {width=pickupViewport.Width,x=pickupViewport.X,y=pickupViewport.Y,verified=pickupViewport.Verified,error=pickupViewport.Error}},in_foreground=active});
        return Task.CompletedTask;
    }
    private (uint Table, uint Hero, int Map, int Scene) ReadGlobals()
    {
        var pointers = Read(BlessClientProfile.CharactersPointer, 8);
        var world = Read(BlessClientProfile.MapAddress, checked((int)(BlessClientProfile.SceneAddress - BlessClientProfile.MapAddress)) + 4);
        return (BlessMemoryParser.UInt32(pointers, 0), BlessMemoryParser.UInt32(pointers, 4), BlessMemoryParser.Int32(world, 0),
            BlessMemoryParser.Int32(world, checked((int)(BlessClientProfile.SceneAddress - BlessClientProfile.MapAddress))));
    }
    private byte[] Read(uint address, int size) { var bytes = new byte[size]; ReadInto(address, bytes); return bytes; }
    private void ReadInto(uint address, byte[] bytes)
    {
        if (!ReadProcessMemory(handle!, (nint)(long)address, bytes, (nuint)bytes.Length, out var read) || read != (nuint)bytes.Length)
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Game memory became unreadable or the process exited. Coverage stopped; missed kills are unknown.");
    }
    private static string ImagePath(SafeProcessHandle process)
    {
        var value = new StringBuilder(32768); int size = value.Capacity;
        if (!QueryFullProcessImageName(process, 0, value, ref size)) throw new Win32Exception(Marshal.GetLastWin32Error());
        return value.ToString();
    }
    private static bool HashMatches(string path)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return Convert.ToHexString(SHA256.HashData(file)).Equals(BlessClientProfile.Sha256, StringComparison.OrdinalIgnoreCase);
    }
    private static bool ActiveView(int pid)
    {
        nint window = GetForegroundWindow(); if (window == 0 || IsIconic(window)) return false;
        GetWindowThreadProcessId(window, out uint owner); return owner == pid;
    }
    public void Dispose() => handle?.Dispose();
    [DllImport("kernel32.dll", SetLastError = true)] private static extern SafeProcessHandle OpenProcess(uint access, bool inherit, int processId);
    [DllImport("kernel32.dll")] private static extern uint GetTickCount();
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool ReadProcessMemory(SafeProcessHandle process, nint address, [Out] byte[] buffer, nuint size, out nuint read);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern bool QueryFullProcessImageName(SafeProcessHandle process, uint flags, StringBuilder name, ref int size);
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool IsIconic(nint window);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out uint processId);
}
