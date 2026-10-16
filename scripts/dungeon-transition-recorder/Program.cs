using System.Buffers.Binary;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Win32.SafeHandles;

const string SupportedHash = "9d81f75cfe64ffcffb4941a5efeefe646990cdd544277fca16278324a9a67ae6";
const uint CharactersPointer = 0x077c8a40;
const uint MapAddress = 0x009eff2c;
const uint SceneAddress = 0x009f0100;
const uint TerrainAddress = 0x089b8668;
const int CharacterSize = 0x570;
const int CharacterCount = 400;
const int TileX = 0xb4;
const int TileY = 0xb8;
const int Name = 0x4a;
const int Live = 0x308;
const int Key = 0x7a;
const int WorldScene = 5;

int pid = args.Length > 0 && int.TryParse(args[0], out int parsed) ? parsed :
    Process.GetProcessesByName("Main").OrderBy(p => p.Id).Select(p => p.Id).FirstOrDefault();
if (pid == 0) throw new InvalidOperationException("No Main.exe process is running.");
string output = args.Length > 1 ? Path.GetFullPath(args[1]) :
    Path.GetFullPath(Path.Combine("artifacts", "dungeon-transition-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"), "observations.jsonl"));
Directory.CreateDirectory(Path.GetDirectoryName(output)!);

using var process = Process.GetProcessById(pid);
string image = process.MainModule?.FileName ?? throw new InvalidOperationException("Main.exe path is unavailable.");
string hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(image))).ToLowerInvariant();
if (!hash.Equals(SupportedHash, StringComparison.OrdinalIgnoreCase))
    throw new InvalidDataException($"Unsupported Main.exe SHA-256 {hash}.");
using var handle = Native.OpenProcess(0x1010, false, pid); // VM_READ + QUERY_LIMITED_INFORMATION only.
if (handle.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error(), "Windows denied read-only game access.");
using var writer = new StreamWriter(output, false, new UTF8Encoding(false)) { AutoFlush = true };
var json = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };
void Write(object value) => writer.WriteLine(JsonSerializer.Serialize(value, json));

using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, eventArgs) => { eventArgs.Cancel = true; stop.Cancel(); };
Write(new { type = "metadata", at = DateTimeOffset.UtcNow, pid, image, sha256 = hash,
    access = "PROCESS_VM_READ|PROCESS_QUERY_LIMITED_INFORMATION", interval_ms = 100,
    note = "Dungeon part is intentionally unclassified until the player labels the observed transition." });
Console.WriteLine($"READY pid={pid} output={output}");

Sample? previous = null;
long count = 0, rejected = 0;
while (!stop.IsCancellationRequested)
{
    long started = Stopwatch.GetTimestamp();
    try
    {
        Sample sample = ReadSample(handle);
        Write(sample);
        count++;
        if (previous is null || sample.Scene != previous.Scene || sample.Map != previous.Map ||
            sample.TileX != previous.TileX || sample.TileY != previous.TileY)
        {
            string position = sample.TileX is null ? "unavailable" : $"{sample.TileX},{sample.TileY}";
            Console.WriteLine($"{sample.At:HH:mm:ss.fff} scene={sample.Scene} map={sample.Map} tile={position} terrain={sample.TerrainFlag?.ToString() ?? "?"}");
        }
        previous = sample;
    }
    catch (Exception error) when (error is Win32Exception or InvalidDataException or ArgumentOutOfRangeException)
    {
        rejected++;
        Write(new { type = "dropped_sample", at = DateTimeOffset.UtcNow, reason = error.Message });
    }
    TimeSpan elapsed = Stopwatch.GetElapsedTime(started);
    try { await Task.Delay(elapsed < TimeSpan.FromMilliseconds(100) ? TimeSpan.FromMilliseconds(100) - elapsed : TimeSpan.FromMilliseconds(1), stop.Token); }
    catch (OperationCanceledException) { }
}
Write(new { type = "summary", at = DateTimeOffset.UtcNow, accepted_samples = count, dropped_samples = rejected });
Console.WriteLine($"STOPPED accepted={count} dropped={rejected} output={output}");

Sample ReadSample(SafeProcessHandle h)
{
    byte[] globalsA = Read(h, CharactersPointer, 8);
    uint table = U32(globalsA, 0), hero = U32(globalsA, 4);
    int map = I32(Read(h, MapAddress, 4), 0), scene = I32(Read(h, SceneAddress, 4), 0);
    if (table < 0x10000 || hero < table || hero >= table + CharacterSize * CharacterCount || (hero - table) % CharacterSize != 0)
        return new("sample", DateTimeOffset.UtcNow, scene, map, null, null, null, null, null, false, "unverified");
    byte[] first = Read(h, hero, CharacterSize), second = Read(h, hero, CharacterSize);
    byte[] globalsB = Read(h, CharactersPointer, 8);
    int mapAfter = I32(Read(h, MapAddress, 4), 0), sceneAfter = I32(Read(h, SceneAddress, 4), 0);
    if (!globalsA.AsSpan().SequenceEqual(globalsB) || map != mapAfter || scene != sceneAfter)
        throw new InvalidDataException("World context changed during the sample.");
    if (first[Live] != 1 || second[Live] != 1 || !first.AsSpan(Key, 2).SequenceEqual(second.AsSpan(Key, 2)) ||
        !first.AsSpan(Name, 32).SequenceEqual(second.AsSpan(Name, 32)))
        throw new InvalidDataException("Hero identity changed during the sample.");
    int x1 = I32(first, TileX), y1 = I32(first, TileY), x2 = I32(second, TileX), y2 = I32(second, TileY);
    bool stable = x1 == x2 && y1 == y2 && x2 is >= 0 and <= 255 && y2 is >= 0 and <= 255;
    float worldX = F32(second, 0x40c), worldY = F32(second, 0x410);
    ushort? terrain = stable && map == 1 ? BinaryPrimitives.ReadUInt16LittleEndian(Read(h, TerrainAddress + (uint)((y2 * 256 + x2) * 2), 2)) : null;
    string? name = Ascii(second.AsSpan(Name, 32));
    return new("sample", DateTimeOffset.UtcNow, scene, map, stable ? x2 : null, stable ? y2 : null,
        float.IsFinite(worldX) ? worldX : null, float.IsFinite(worldY) ? worldY : null, terrain, scene == WorldScene, "unverified", name);
}

static byte[] Read(SafeProcessHandle h, uint address, int size)
{
    byte[] value = new byte[size];
    if (!Native.ReadProcessMemory(h, (nint)(long)address, value, (nuint)size, out nuint read) || read != (nuint)size)
        throw new Win32Exception(Marshal.GetLastWin32Error(), $"Read failed at 0x{address:x8}.");
    return value;
}
static uint U32(byte[] b, int at) => BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(at, 4));
static int I32(byte[] b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(at, 4));
static float F32(byte[] b, int at) => BitConverter.Int32BitsToSingle(I32(b, at));
static string? Ascii(ReadOnlySpan<byte> b)
{
    int end = b.IndexOf((byte)0); if (end >= 0) b = b[..end];
    return b.Length > 0 && b.ToArray().All(v => v is >= 32 and <= 126) ? Encoding.ASCII.GetString(b) : null;
}

sealed record Sample(string Type, DateTimeOffset At, int Scene, int Map, int? TileX, int? TileY,
    float? WorldX, float? WorldY, ushort? TerrainFlag, bool WorldActive, string DungeonPart, string? CharacterName = null);

static class Native
{
    [DllImport("kernel32.dll", SetLastError = true)] public static extern SafeProcessHandle OpenProcess(uint access, bool inherit, int processId);
    [DllImport("kernel32.dll", SetLastError = true)] public static extern bool ReadProcessMemory(SafeProcessHandle process, nint address, [Out] byte[] buffer, nuint size, out nuint read);
}
