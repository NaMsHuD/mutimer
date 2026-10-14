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
    private readonly HeroDeathObserver heroDeaths=new();
    private readonly NearbyPlayerDiagnostic nearbyDiagnostic=new(
        Environment.GetEnvironmentVariable("MUTIMER_EXPERIMENTAL_NEARBY_DIAGNOSTIC")=="1",
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MuTimer","Diagnostics"));
    private readonly DeathCombatTracker deathCombat=new();
    private readonly Dictionary<int,string> itemNames=new();
    public BlessProcessClient(Action<object> publish, Func<int>? combatSelection = null) { this.publish = publish; this.combatSelection = combatSelection ?? (() => -2); }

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
                    var match = ClientCompatibility.Check(path);
                    result.Add(new { pid = process.Id, label = $"Main.exe · PID {process.Id} · {(match.Supported ? match.Exact ? "supported build" : "compatible build · hash updated locally" : match.Discovery is null ? "update required" : "update required · code pattern found for review")}", supported = match.Supported, hash = match.Sha256, compatible = match.Supported && !match.Exact });
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException or Win32Exception or InvalidOperationException or InvalidDataException)
                { result.Add(new { pid = process.Id, label = $"Main.exe · PID {process.Id} · unavailable", supported = false }); }
            }
        }
        if (result.Count == 0 && ClientCompatibility.RememberedInstallation() is string installed)
        {
            try
            {
                var match = ClientCompatibility.Check(installed);
                result.Add(new { pid = 0, label = $"Installed Main.exe · {(match.Supported ? "start the game to connect" : "update required")}", supported = match.Supported, hash = match.Sha256, compatible = match.Supported && !match.Exact });
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException) { }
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
        var match = ClientCompatibility.Check(path);
        var profile = match.Profile;
        if (!Path.GetFileName(path).Equals("Main.exe", StringComparison.OrdinalIgnoreCase) || profile is null)
            throw new InvalidDataException("This Main.exe does not match the analyzed build. Update the client profile before connecting; no offsets were tried.");
        BlessClientProfile.Select(profile);
        publish(new{type="clientFiles",folder=Path.GetDirectoryName(path)});
        // The supplied PE has relocations stripped and a fixed image base. Verify loaded code as well.
        var dos = Read(BlessClientProfile.ImageBase, 64);
        int peOffset = BlessMemoryParser.Int32(dos, 0x3c);
        if (dos[0] != 'M' || dos[1] != 'Z' || peOffset is < 64 or > 1048576) throw new InvalidDataException("Unsupported loaded image.");
        var pe = Read(BlessClientProfile.ImageBase + (uint)peOffset, 88);
        if (BlessMemoryParser.UInt32(pe, 0) != 0x4550 || BinaryPrimitives.ReadUInt16LittleEndian(pe.AsSpan(4, 2)) != 0x14c ||
            BinaryPrimitives.ReadUInt16LittleEndian(pe.AsSpan(24, 2)) != 0x10b || BlessMemoryParser.UInt32(pe, 52) != BlessClientProfile.ImageBase ||
            BlessMemoryParser.UInt32(pe, 80) != profile.ImageSize) throw new InvalidDataException("Loaded client layout does not match the profile.");
        if (!Read(profile.DeathProofAddress, profile.DeathProof.Length).AsSpan().SequenceEqual(profile.DeathProof)) throw new InvalidDataException("Loaded death-handler code differs from the analyzed executable. Observations stopped.");
        try { ClientCompatibility.RecordCompatible(match); ClientCompatibility.RememberInstallation(path); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        publish(new { type = "clientStatus", status = "connected", message = $"Watching Main.exe · PID {pid} · waiting for a world session" });
        long lastStatus = 0, lastPlayerPublish = 0; int deathCount = 0;
        var noticeParser = PublicNoticeParser.FromCatalogue(Path.Combine(AppContext.BaseDirectory, "Web", "boss-catalogue.json"));
        var noticeSession = Guid.NewGuid().ToString("N"); long noticeSequence = 0;
        while (!cancellation.IsCancellationRequested)
        {
            var clock = Stopwatch.GetTimestamp();
            var globals = ReadGlobals();
            ServerObservation? selectedServer=null;try{selectedServer=ServerParser.Read(Read);}catch(Exception e)when(e is Win32Exception or InvalidDataException){}
            var monsters = new List<MonsterObservation>(); var players = new List<NearbyPlayer>(); string? mapName = null; bool worldSession = false;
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
                    players = NearbyPlayerParser.ParseStable(first, second, heroOffset);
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
                    if(BlessMapNames.ValidPointer(attributes)&&tick-lastPlayerPublish>=1000){try{equipment=EquipmentParser.Read(Read,attributes);}catch(Exception e)when(e is Win32Exception or InvalidDataException){equipmentError=e.Message;}}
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
            if (globals != sampledGlobals) { player = null; stats = null; bonuses = null;equipment=null;activeBuffs=null; publicNotices.Clear(); targets.Clear(); points.Clear(); players.Clear(); session = 0; pointsReady=false; }
            int selection=combatSelection();
            var gameTarget=session==0?null:CombatParser.CurrentTarget(first,second,checked((int)(globals.Hero-globals.Table)),monsters,targets);
            CombatTarget? focused=selection>=0?targets.FirstOrDefault(item=>item.Id==selection):gameTarget;
            string combatSession=noticeSession+":"+session.ToString("X16")+":"+globals.Map;
            bool combatActive=pointsReady&&session!=0;
            var hits=combatTracker.ObserveAll(combatActive?combatSession:null,targets,points,tick);
            long observedAt=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            CharacterRender? rendered=null;int renderOffset=session==0?-1:checked((int)(globals.Hero-globals.Table));
            float heroX=renderOffset<0?float.NaN:BitConverter.Int32BitsToSingle(BlessMemoryParser.Int32(second,renderOffset+0x40c));
            float heroY=renderOffset<0?float.NaN:BitConverter.Int32BitsToSingle(BlessMemoryParser.Int32(second,renderOffset+0x410));
            // Item 1: remote players whose target field points at the hero. A lead for the death log, never a confirmed killer.
            int heroTileX=renderOffset<0?-1:BlessMemoryParser.Int32(second,renderOffset+BlessClientProfile.TileX),heroTileY=renderOffset<0?-1:BlessMemoryParser.Int32(second,renderOffset+BlessClientProfile.TileY);
            var attackers=NearbyPlayerParser.Candidates(players,renderOffset<0?-1:renderOffset/BlessClientProfile.CharacterSize,heroTileX,heroTileY);
            nearbyDiagnostic.Observe(session==0?null:combatSession,globals.Map,renderOffset<0?-1:renderOffset/BlessClientProfile.CharacterSize,
                heroTileX,heroTileY,stats,players,first,second,observedAt);
            deathCombat.Observe(session==0?null:combatSession,stats,points,heroX,heroY,tick,observedAt,attackers);
            if(renderOffset>=0){try{rendered=RenderModelParser.Read(first.AsSpan(renderOffset,BlessClientProfile.CharacterSize),second.AsSpan(renderOffset,BlessClientProfile.CharacterSize),Read);}catch(Exception e)when(e is Win32Exception or InvalidDataException){}if(heroDeaths.Observe(combatSession,first.AsSpan(renderOffset,BlessClientProfile.CharacterSize),second.AsSpan(renderOffset,BlessClientProfile.CharacterSize)))publish(new{type="playerDeathUnclassified",id="death:"+noticeSession+":"+observedAt,at=observedAt,map=mapName,x=BlessMemoryParser.Int32(second,renderOffset+BlessClientProfile.TileX),y=BlessMemoryParser.Int32(second,renderOffset+BlessClientProfile.TileY),victim_is_self=true,pvp_confirmed=false,source="Observed self death; cause not exposed by client",hp=stats?.Hp,max_hp=stats?.MaxHp,sd=stats?.Sd,max_sd=stats?.MaxSd,damage_samples=deathCombat.Recent(observedAt).Select(sample=>new{at=sample.At,direction=sample.Direction,kind=sample.Kind,amount=sample.Amount,evidence=sample.Evidence,attacker=sample.Attacker})});}else heroDeaths.Observe(null,ReadOnlySpan<byte>.Empty,ReadOnlySpan<byte>.Empty);
            if(rendered is not null)publish(new{type="characterPose",session=session.ToString("X16"),at=observedAt,action=rendered.action,frame=rendered.frame});
            // Establish context before hits. Capture all nearby mobs regardless of the chosen view.
            if(tick-lastPlayerPublish>=1000||hits.Count>0)
                publish(new {type="combatSnapshot",session=combatSession,map=globals.Map,at=observedAt,target=combatActive?new {id=-2,type=-2,name="Nearby mobs"}:null,
                    current_target=focused is null?null:new {id=focused.Id,type=focused.Type,name=focused.Name},targets=targets.Take(100).Select(item=>new {id=item.Id,type=item.Type,name=item.Name}),readable=pointsReady,world_active=session!=0});
            if(hits.Count>0)publish(new {type="targetDamage",session=combatSession,target_id=-2,target_type=-2,at=observedAt,samples=hits.Select(hit=>new {observed_at=observedAt,damage=hit.Damage,kind=hit.Kind,double_visual=hit.DoubleVisual,compact=hit.Compact,mob_id=hit.TargetId,mob_type=hit.TargetType,mob_name=hit.TargetName})});
            if (tick - lastPlayerPublish >= 1000)
            {
                publish(new { type = "playerObservation", player = player is null ? null : new { nickname = BlessMemoryParser.HeroNickname(first,second,checked((int)(globals.Hero-globals.Table))), class_id = player.ClassId, render_model=rendered?.Wire(), level = player.Level, xp = player.Experience,
                    next_xp = player.NextExperience, session = session.ToString("X16"), equipment=equipment?.Wire(),equipment_error=equipmentError,active_buffs=activeBuffs?.Order().ToArray(),bonuses = bonuses is null ? null : new { sources=bonuses.Sources.Select(source=>new {id=source.Id,name=source.Name,values=source.Values,active=activeBuffs is not null&&ActiveBuffParser.SourceIds.TryGetValue(source.Id,out int buffId)&&activeBuffs.Contains(buffId),active_verified=activeBuffs is not null}),attack_speed=bonuses.AttackSpeed,magic_speed=bonuses.MagicSpeed,active_verified=activeBuffs is not null }, stats=stats is null?null:new {strength=stats.Strength,agility=stats.Agility,vitality=stats.Vitality,energy=stats.Energy,command=stats.Command,hp=stats.Hp,max_hp=stats.MaxHp,sd=stats.Sd,max_sd=stats.MaxSd,max_mana=stats.MaxMana,max_ag=stats.MaxAg} }, player_error=playerError, world_active = session != 0, server=selectedServer?.Wire(),map = globals.Map, map_name = mapName, at = observedAt });
                // Item 2: read-only roster of ordinary nearby players, from the same stable character-table reads.
                publish(new { type = "nearbyPlayers", session = session.ToString("X16"), at = observedAt, world_active = session != 0,
                    players = session == 0 ? Array.Empty<object>() : NearbyPlayerParser.Wire(players, renderOffset < 0 ? -1 : renderOffset / BlessClientProfile.CharacterSize, heroTileX, heroTileY) });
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
            if (tick - lastStatus >= 2000)
            {
                publish(new { type = "clientStatus", status = "connected", message = mapName is null ? "Waiting for a readable world session · no kills inferred" :
                    $"{mapName} · {selectedServer?.Realm} {selectedServer?.Label} · {monsters.Count} nearby monsters · {deathCount} death transitions observed · local view coverage" });
                lastStatus = tick;
            }
            // Between full table scans, read only up to 40 recently verified mob slots
            // and the small floating-number table. This improves damage observation
            // cadence without doubling the full 400-record memory scan.
            if(combatActive&&targets.Count>0&&Stopwatch.GetElapsedTime(clock)<TimeSpan.FromMilliseconds(50))
                await Task.Delay(TimeSpan.FromMilliseconds(50)-Stopwatch.GetElapsedTime(clock),cancellation);
            if(combatActive&&targets.Count>0&&ReadGlobals()==globals)
            {
                try
                {
                    var nearest=targets.OrderBy(t=>Math.Pow(t.X-heroX,2)+Math.Pow(t.Y-heroY,2)).Take(40).ToArray();
                    var refreshed=CombatFastSampler.Refresh(globals.Table,monsters,nearest,Read);
                    var fastPoints=CombatParser.Points(Read(CombatParser.PointsAddress,CombatParser.PointsSize),Read(CombatParser.PointsAddress,CombatParser.PointsSize));
                    if(ReadGlobals()==globals)
                    {
                        long fastAt=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                        long fastTick=(long)(Stopwatch.GetTimestamp()*(1000.0/Stopwatch.Frequency));
                        var fastHits=combatTracker.ObserveAll(combatSession,refreshed,fastPoints,fastTick);
                        if(fastHits.Count>0)publish(new {type="targetDamage",session=combatSession,target_id=-2,target_type=-2,at=fastAt,
                            samples=fastHits.Select(hit=>new {observed_at=fastAt,damage=hit.Damage,kind=hit.Kind,double_visual=hit.DoubleVisual,compact=hit.Compact,mob_id=hit.TargetId,mob_type=hit.TargetType,mob_name=hit.TargetName})});
                    }
                }
                catch(Exception error)when(error is Win32Exception or InvalidDataException){}
            }
            var elapsed = Stopwatch.GetElapsedTime(clock);
            await Task.Delay(elapsed < TimeSpan.FromMilliseconds(100) ? TimeSpan.FromMilliseconds(100) - elapsed : TimeSpan.FromMilliseconds(1), cancellation);
        }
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
