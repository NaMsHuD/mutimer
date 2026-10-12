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
        if (BlessClientProfile.LiteralMaps.TryGetValue(map, out var literal)) return literal;
        if (!BlessClientProfile.MapTextIds.TryGetValue(map, out int key))
        {
            if (map is < 0 or > 9) return null;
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
    public BlessProcessClient(Action<object> publish, Func<int>? combatSelection = null) { this.publish = publish; this.combatSelection = combatSelection ?? (() => -1); }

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
        while (!cancellation.IsCancellationRequested)
        {
            var clock = Stopwatch.GetTimestamp();
            var globals = ReadGlobals();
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
                        if (mapName is not null) mapNames[globals.Map] = mapName;
                    }
                    if (mapName is not null) monsters = BlessMemoryParser.ParseStable(first, second);
                }
            }
            bool activeView = ActiveView(pid);
            long tick = (long)(Stopwatch.GetTimestamp() * (1000.0 / Stopwatch.Frequency));
            // Include the hero's object key so a same-map character change invalidates the baseline.
            ulong session = !worldSession ? 0 : (ulong)globals.Hero << 16;
            if (session != 0) session |= BinaryPrimitives.ReadUInt16LittleEndian(second.AsSpan(checked((int)(globals.Hero - globals.Table)) + BlessClientProfile.Key, 2));
            PlayerObservation? player = null; ObservedStats? stats = null; BonusSnapshot? bonuses = null; var publicNotices = new List<string>();
            var points = new List<DamagePoint>(); var targets = new List<CombatTarget>(); bool pointsReady=false;
            if (session != 0)
            {
                try
                {
                    uint attributes = BlessMemoryParser.UInt32(Read(ClientExtraParser.AttributesPointer, 4), 0);
                    if (BlessMapNames.ValidPointer(attributes)) {
                        player = ClientExtraParser.Player(Read(attributes + 0xb, 17), Read(attributes + 0xb, 17));
                        stats = CombatParser.Stats(Read(attributes + 0x1c, 64), Read(attributes + 0x1c, 64));
                        if (attributes != BlessMemoryParser.UInt32(Read(ClientExtraParser.AttributesPointer,4),0)) { player=null;stats=null; }
                    }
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
                catch (Exception error) when (error is Win32Exception or InvalidDataException) { }
                try { points = CombatParser.Points(Read(CombatParser.PointsAddress,CombatParser.PointsSize),Read(CombatParser.PointsAddress,CombatParser.PointsSize)); targets=CombatParser.Targets(monsters,first,second); pointsReady=true; }
                catch (Exception error) when (error is Win32Exception or InvalidDataException) { }
            }
            var sampledGlobals = ReadGlobals();
            if (globals != sampledGlobals) { player = null; stats = null; bonuses = null; publicNotices.Clear(); targets.Clear(); points.Clear(); session = 0; pointsReady=false; }
            int selection=combatSelection(); CombatTarget? selected=targets.FirstOrDefault(item=>item.Id==selection);
            if (selection<0&&globals.Map==110) { var worms=targets.Where(item=>item.Name.Equals("Worm",StringComparison.OrdinalIgnoreCase)||System.Text.RegularExpressions.Regex.IsMatch(item.Name,@"\A[0-9]+(?:\.[0-9]+)?[KM]?\s+DPS\z",System.Text.RegularExpressions.RegexOptions.IgnoreCase)).ToArray(); if(worms.Length==1)selected=worms[0]; }
            string combatSession=noticeSession+":"+session.ToString("X16")+":"+globals.Map;
            if(selection==-2 && pointsReady && session!=0)selected=new CombatTarget(-2,-2,"Visible monsters",0,0);
            if(!pointsReady)selected=null;
            var hits=selection==-2 ? combatTracker.ObserveAll(session==0||!pointsReady?null:combatSession,targets,points,tick) : combatTracker.Observe(session==0?null:combatSession,selected,points,tick);
            if(hits.Count>0&&selected is not null)publish(new {type="targetDamage",session=combatSession,target_id=selected.Id,target_type=selected.Type,at=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),samples=hits.Select(hit=>new {damage=hit.Damage,kind=hit.Kind,double_visual=hit.DoubleVisual,compact=hit.Compact,mob_id=hit.TargetId,mob_type=hit.TargetType,mob_name=hit.TargetName})});
            if (tick - lastPlayerPublish >= 1000)
            {
                publish(new { type = "playerObservation", player = player is null ? null : new { nickname = BlessMemoryParser.HeroNickname(first,second,checked((int)(globals.Hero-globals.Table))), class_id = player.ClassId, level = player.Level, xp = player.Experience,
                    next_xp = player.NextExperience, session = session.ToString("X16"), bonuses = bonuses is null ? null : new { sources=bonuses.Sources.Select(source=>new {id=source.Id,name=source.Name,values=source.Values}),attack_speed=bonuses.AttackSpeed,magic_speed=bonuses.MagicSpeed,active_verified=false }, stats=stats is null?null:new {strength=stats.Strength,agility=stats.Agility,vitality=stats.Vitality,energy=stats.Energy,command=stats.Command,max_hp=stats.MaxHp,max_mana=stats.MaxMana,max_ag=stats.MaxAg} }, world_active = session != 0, map = globals.Map, map_name = mapName, at = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() });
                publish(new {type="combatSnapshot",session=combatSession,map=globals.Map,at=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),target=selected is null?null:new {id=selected.Id,type=selected.Type,name=selected.Name},targets=targets.Take(100).Select(item=>new {id=item.Id,type=item.Type,name=item.Name})});
                lastPlayerPublish = tick;
            }
            foreach (string text in noticeTracker.Observe(session == 0 ? null : session.ToString("X16"), publicNotices, tick))
            {
                if(globals.Map==110) {
                    var label=System.Text.RegularExpressions.Regex.Match(text,@"\A([0-9]+(?:\.[0-9]+)?)([KM]?)\s+DPS\z",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    if(label.Success&&double.TryParse(label.Groups[1].Value,System.Globalization.NumberStyles.AllowDecimalPoint,System.Globalization.CultureInfo.InvariantCulture,out double reported)) {
                        reported*=label.Groups[2].Value.Equals("K",StringComparison.OrdinalIgnoreCase)?1000:label.Groups[2].Value.Equals("M",StringComparison.OrdinalIgnoreCase)?1000000:1;
                        if(double.IsFinite(reported)&&reported<=1e12)publish(new {type="wormDpsReport",dps=reported,at=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()});
                    }
                }
                var fact = noticeParser.Parse(text); if (fact is null) continue;
                publish(new { type = "publicNotice", id = "notice:" + noticeSession + ":" + ++noticeSequence, kind = fact.Kind, name = fact.Name, map = fact.Map,
                    phase = fact.Phase, at = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() });
            }
            var batch = tracker.Observe(globals.Scene, globals.Map, mapName, session, activeView, monsters, tick, DateTimeOffset.UtcNow);
            deathCount += batch.DeathCount;
            if (batch.Events.Count != 0) publish(new { type = "clientEvents", payload = new { events = batch.Events } });
            publish(new { type = "clientSnapshot", payload = batch.Snapshot });
            if (tick - lastStatus >= 2000)
            {
                publish(new { type = "clientStatus", status = "connected", message = mapName is null ? "Waiting for a readable world session · no kills inferred" :
                    $"{mapName} · {monsters.Count} nearby monsters · {deathCount} death transitions observed · local view coverage" });
                lastStatus = tick;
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
