using System;
using System.IO;
using System.Text.Json;
using System.Collections.Generic;

namespace MuTimer;

public sealed record LoadResult(JsonElement? State, string? Warning, bool Blocked);
public static class Storage
{
    public static void Validate(JsonElement state)
    {
        if (state.ValueKind != JsonValueKind.Object || !state.TryGetProperty("schemaVersion", out var version) ||
            version.ValueKind != JsonValueKind.Number || (version.GetInt32() != 1 && version.GetInt32() != 2) ||
            !state.TryGetProperty("timers", out var timers) || timers.ValueKind != JsonValueKind.Array || timers.GetArrayLength() > 500 ||
            !state.TryGetProperty("history", out var history) || history.ValueKind != JsonValueKind.Array || history.GetArrayLength() > 20000 ||
            !state.TryGetProperty("settings", out var settings) || settings.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("Unsupported saved state; the original file is preserved.");
        CompanionConfig.Validate(state);
    }
    public static LoadResult Load(string path)
    {
        if (!File.Exists(path) && !File.Exists(path + ".bak")) return new(null, null, false);
        if (Read(path, out var value, out var primaryError)) return new(value, null, false);
        if (Read(path + ".bak", out value, out var backupError)) return new(value, "The last valid backup was recovered. The damaged original is preserved. " + primaryError, false);
        return new(null, $"{primaryError} {backupError} Original files are preserved. Use a backup or archive the files in Settings.", true);
    }
    public static JsonElement LoadBackup(string path)
    {
        if (Read(path + ".bak", out var state, out var issue)) return state!.Value;
        throw new InvalidDataException(issue + " Existing files have not been changed.");
    }
    public static string ArchiveAndSave(string path, JsonElement state)
    {
        Validate(state);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(state);
        if (bytes.Length > 4 * 1024 * 1024) throw new InvalidDataException("Saved state exceeds 4 MB.");
        var archive = Path.Combine(Path.GetDirectoryName(path)!, "Recovery", DateTimeOffset.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(archive);
        // Copy all originals successfully before replacing any active state file.
        foreach (var original in new[] { path, path + ".bak" })
            if (File.Exists(original))
            {
                using var input = new FileStream(original, FileMode.Open, FileAccess.Read, FileShare.Read);
                using var output = new FileStream(Path.Combine(archive, Path.GetFileName(original)), FileMode.CreateNew, FileAccess.Write, FileShare.None);
                input.CopyTo(output); output.Flush(true);
            }
        Save(path, state);
        // Recovery starts a valid rolling backup too; the rejected previous backup
        // is already preserved in the archive, not kept as the active fallback.
        Save(path, state);
        return archive;
    }
    public static void VerifyWritable(string path, JsonElement state)
    {
        Validate(state);
        // An actual atomic write verifies both folder and destination permissions.
        // Preserve the older backup when the active state has not changed.
        var bytes = JsonSerializer.SerializeToUtf8Bytes(state);
        if (bytes.Length > 4 * 1024 * 1024) throw new InvalidDataException("Saved state exceeds 4 MB. Export a backup before continuing.");
        Atomic(path, bytes, () => Read(path, out _), preserveExistingBackup: true);
    }
    private static bool Read(string path, out JsonElement? value) => Read(path, out value, out _);
    private static bool Read(string path, out JsonElement? value, out string? issue)
    {
        value = null; issue = null;
        try
        {
            if (!File.Exists(path)) { issue = Path.GetFileName(path) + " is missing or inaccessible."; return false; }
            if (new FileInfo(path).Length > 4 * 1024 * 1024) { issue = Path.GetFileName(path) + " exceeds the supported 4 MB size."; return false; }
            using var doc = JsonDocument.Parse(File.ReadAllBytes(path), new JsonDocumentOptions { MaxDepth = 64 });
            Validate(doc.RootElement); value = doc.RootElement.Clone(); return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or InvalidOperationException or FormatException) { issue = Path.GetFileName(path) + ": " + error.Message; return false; }
    }
    public static void Save(string path, JsonElement value)
    {
        Validate(value);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(value);
        if (bytes.Length > 4 * 1024 * 1024) throw new InvalidDataException("Saved state exceeds 4 MB. Export a backup before continuing.");
        Atomic(path, bytes, () => Read(path, out _));
    }
    public static void Atomic(string path, byte[] bytes, Func<bool> valid, bool preserveExistingBackup = false)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { file.Write(bytes); file.Flush(true); }
            if (!File.Exists(path)) File.Move(temp, path);
            else if (valid()) File.Replace(temp, path, preserveExistingBackup ? null : path + ".bak", true);
            else { File.Copy(path, path + ".corrupt-" + Guid.NewGuid().ToString("N")); File.Move(temp, path, true); }
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
    public static (HashSet<string> Keys, bool Blocked) LoadAlerts(string path)
    {
        if (!File.Exists(path) && !File.Exists(path + ".bak")) return (new(StringComparer.Ordinal), false);
        if (ReadAlerts(path, out var keys) || ReadAlerts(path + ".bak", out keys)) return (keys, false);
        return (new(StringComparer.Ordinal), true);
    }
    private static bool ReadAlerts(string path, out HashSet<string> keys)
    {
        keys = new(StringComparer.Ordinal);
        try
        {
            if (!File.Exists(path) || new FileInfo(path).Length > 4 * 1024 * 1024) return false;
            using var doc = JsonDocument.Parse(File.ReadAllBytes(path));
            var items = doc.RootElement.GetProperty("keys");
            if (items.ValueKind != JsonValueKind.Array || items.GetArrayLength() > 50000) return false;
            foreach (var item in items.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(item.GetString())) return false;
                var key = item.GetString()!;
                var legacy = key.Split(':')[0];
                keys.Add(Guid.TryParse(legacy, out _) ? legacy : key);
            }
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or KeyNotFoundException) { return false; }
    }
    public static void SaveAlerts(string path, HashSet<string> keys) => Atomic(path, JsonSerializer.SerializeToUtf8Bytes(new { schemaVersion = 2, keys }), () => ReadAlerts(path, out _));
    public static List<JsonElement> Due(JsonElement state, long now, HashSet<string> delivered)
    {
        var due = new List<JsonElement>();
        if (state.GetProperty("schemaVersion").GetInt32() != 2) return due;
        var lead = state.GetProperty("settings").GetProperty("leadSeconds").GetDouble() * 1000;
        foreach (var timer in state.GetProperty("timers").EnumerateArray())
            if (timer.GetProperty("alertAt").ValueKind == JsonValueKind.Number && now >= timer.GetProperty("alertAt").GetInt64() - lead && !delivered.Contains(timer.GetProperty("eventId").GetString()!)) due.Add(timer);
        return due;
    }
}
