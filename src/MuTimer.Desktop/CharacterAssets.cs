using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MuTimer;

// Explicitly supplied, authorized exports. No game archive/code extraction.
public sealed record CharacterAssetPack(JsonElement Manifest,Dictionary<string,string> Models);
public static class CharacterAssets
{
    public const int MaximumBytes=64*1024*1024;
    public static CharacterAssetPack Read(byte[] bytes)
    {
        if(bytes.Length>MaximumBytes)throw new InvalidDataException("Asset packs must be at most 64 MB.");
        using var zip=new ZipArchive(new MemoryStream(bytes),ZipArchiveMode.Read);
        if(zip.Entries.Count is <2 or >65||zip.Entries.Sum(e=>e.Length)>MaximumBytes||zip.Entries.Select(e=>e.FullName).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=zip.Entries.Count)throw new InvalidDataException("Invalid or oversized asset pack.");
        if(zip.Entries.Any(e=>e.FullName!="manifest.json"&&!Regex.IsMatch(e.FullName,"^[A-Za-z0-9_-][A-Za-z0-9_.-]{0,100}\\.glb$")))throw new InvalidDataException("Use manifest.json and GLB files at the ZIP root.");
        var entry=zip.GetEntry("manifest.json")??throw new InvalidDataException("The asset manifest is missing.");
        if(entry.Length>256*1024)throw new InvalidDataException("Asset manifest is too large.");
        using var stream=entry.Open();using var doc=JsonDocument.Parse(stream);var root=doc.RootElement;
        if(root.GetProperty("version").GetInt32()!=1)throw new InvalidDataException("Unsupported asset manifest version.");
        var referenced=new HashSet<string>();int count=0;
        foreach(string group in new[]{"classes","items","avatars"})if(root.TryGetProperty(group,out var list)){
            if(list.ValueKind!=JsonValueKind.Array||list.GetArrayLength()>256)throw new InvalidDataException("Invalid asset mapping list.");
            foreach(var model in list.EnumerateArray()){
                string file=model.GetProperty("file").GetString()??"";
                if(!Regex.IsMatch(file,"^[A-Za-z0-9_-][A-Za-z0-9_.-]{0,100}\\.glb$")||zip.GetEntry(file) is null)throw new InvalidDataException("A mapped model is missing.");
                referenced.Add(file);count++;
            }
        }
        if(count==0)throw new InvalidDataException("Map at least one class, item or exact avatar.");
        var models=new Dictionary<string,string>();
        foreach(string file in referenced){var model=zip.GetEntry(file)!;if(model.Length is <20 or >16*1024*1024)throw new InvalidDataException("Each GLB must be at most 16 MB.");using var source=model.Open();using var target=new MemoryStream();source.CopyTo(target);var content=target.ToArray();ValidateGlb(content);models[file]=Convert.ToBase64String(content);}
        return new(root.Clone(),models);
    }
    public static void ValidateGlb(ReadOnlySpan<byte> bytes)
    {
        if(bytes.Length<20||BinaryPrimitives.ReadUInt32LittleEndian(bytes)!=0x46546c67||BinaryPrimitives.ReadUInt32LittleEndian(bytes[4..])!=2||BinaryPrimitives.ReadUInt32LittleEndian(bytes[8..])!=bytes.Length)throw new InvalidDataException("Invalid GLB header.");
        int length=checked((int)BinaryPrimitives.ReadUInt32LittleEndian(bytes[12..]));
        if(length<2||length>bytes.Length-20||BinaryPrimitives.ReadUInt32LittleEndian(bytes[16..])!=0x4e4f534a)throw new InvalidDataException("GLB JSON is missing.");
        using var json=JsonDocument.Parse(bytes.Slice(20,length).ToArray());
        void Check(JsonElement value){
            if(value.ValueKind==JsonValueKind.Object){foreach(var p in value.EnumerateObject()){if(p.Name=="uri")throw new InvalidDataException("Embed textures and buffers in GLB; external or data URLs are not accepted.");Check(p.Value);}}
            else if(value.ValueKind==JsonValueKind.Array)foreach(var child in value.EnumerateArray())Check(child);
        }
        Check(json.RootElement);
    }
}
