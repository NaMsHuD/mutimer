using System;
using System.Buffers.Binary;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace MuTimer;

public sealed record ClientBuildMatch(string Sha256, BlessBuildProfile? Profile, bool Exact)
{
    public bool Supported => Profile is not null;
    public ClientPatternDiscovery? Discovery { get; init; }
}

public static class ClientCompatibility
{
    private static string LocalDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MuTimer");
    // A changed resource, certificate or file header changes the full hash without
    // changing the executable code that contains the memory layout. Never accept an
    // unknown .text section merely because its file is named Main.exe.
    public static ClientBuildMatch Check(string path)
    {
        if (!Path.GetFileName(path).Equals("Main.exe", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Select the game's Main.exe.");
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (stream.Length < 0 || stream.Length > 128 * 1024 * 1024) throw new InvalidDataException("Invalid Main.exe size.");
        byte[] file = new byte[checked((int)stream.Length)];
        stream.ReadExactly(file);
        string hash = Convert.ToHexString(SHA256.HashData(file)).ToLowerInvariant();
        var exact = BlessClientProfile.Find(hash);
        if (exact is not null) return new(hash, exact, true);
        if (file.Length < 0x100 || file[0] != 'M' || file[1] != 'Z') return new(hash, null, false);
        int pe = BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(0x3c, 4));
        if (pe < 0x40 || pe > file.Length - 0x100 || BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(pe, 4)) != 0x4550)
            return new(hash, null, false);
        int count = BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(pe + 6, 2));
        int optional = BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(pe + 20, 2));
        int header = pe + 24;
        if (optional < 60 || count is < 1 or > 32 || (long)header + optional + count * 40 > file.Length)
            return new(hash, null, false);
        if (BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(header, 2)) != 0x10b ||
            BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(header + 28, 4)) != BlessClientProfile.ImageBase)
            return new(hash, null, false);
        uint imageSize = BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(header + 56, 4));
        string? textHash = null, rdataHash = null, dataHash = null;
        ClientPatternDiscovery? discovery = null;
        for (int section = 0; section < count; section++)
        {
            int start = header + optional + section * 40;
            string name = Encoding.ASCII.GetString(file, start, 8).TrimEnd('\0');
            if (name is not (".text" or ".rdata" or ".data")) continue;
            uint length = BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(start + 16, 4));
            uint offset = BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(start + 20, 4));
            uint virtualAddress = BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(start + 12, 4));
            if (length == 0 || (ulong)offset + length > (ulong)file.Length) return new(hash, null, false);
            string sectionHash = Convert.ToHexString(SHA256.HashData(file.AsSpan((int)offset, (int)length))).ToLowerInvariant();
            if (name == ".text") {textHash = sectionHash;if(virtualAddress <= uint.MaxValue-BlessClientProfile.ImageBase)
                discovery=ClientCodePatterns.Discover(file.AsSpan((int)offset,(int)length),BlessClientProfile.ImageBase+virtualAddress);}
            else if (name == ".rdata") rdataHash = sectionHash;
            else dataHash = sectionHash;
        }
        var profile = BlessClientProfile.All.FirstOrDefault(item => item.ImageSize == imageSize && item.TextSha256 == textHash && item.RdataSha256 == rdataHash && item.DataSha256 == dataHash);
        return new(hash, profile, false){Discovery=discovery};
    }

    // An audit record only. Check() always revalidates the executable and never
    // trusts this file as an allow-list for process memory access.
    public static void RecordCompatible(ClientBuildMatch match)
    {
        if (match.Profile is null || match.Exact) return;
        string directory = LocalDirectory;
        Directory.CreateDirectory(directory);
        string destination = Path.Combine(directory, "compatible-client.json");
        string temporary = destination + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(new { sha256 = match.Sha256, profile = match.Profile.Id, verified_at = DateTimeOffset.UtcNow }));
        File.Move(temporary, destination, true);
    }

    public static void RememberInstallation(string path)
    {
        Directory.CreateDirectory(LocalDirectory);
        string destination = Path.Combine(LocalDirectory, "client-installation.json");
        string temporary = destination + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(new { path }));
        File.Move(temporary, destination, true);
    }

    public static string? RememberedInstallation()
    {
        string file = Path.Combine(LocalDirectory, "client-installation.json");
        if (!File.Exists(file)) return null;
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            string? path = doc.RootElement.GetProperty("path").GetString();
            return path is not null && Path.IsPathFullyQualified(path) && Path.GetFileName(path).Equals("Main.exe", StringComparison.OrdinalIgnoreCase) && File.Exists(path) ? path : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or ArgumentException or System.Collections.Generic.KeyNotFoundException) { return null; }
    }
}
