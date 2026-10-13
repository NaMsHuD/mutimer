using System.IO;
using System.Text.Json;
using China1.Core;

namespace China1.Desktop;

internal sealed class BossTrackerStore
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    private readonly string directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "China1");
    private string Pathname => Path.Combine(directory, "boss-history.json");
    public BossTracker Tracker { get; }

    public BossTrackerStore(string cataloguePath)
    {
        IReadOnlyList<BossDefinition> bosses;
        try { bosses = File.Exists(cataloguePath) ? BossTracker.LoadCatalogue(cataloguePath) : []; }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            CrashLog.Write("boss-catalogue-load", error); bosses = [];
        }
        IReadOnlyList<BossKill> history = [];
        try
        {
            if (File.Exists(Pathname)) history = JsonSerializer.Deserialize<BossKill[]>(File.ReadAllBytes(Pathname), Json) ?? [];
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            CrashLog.Write("boss-history-load", error);
        }
        Tracker = new(bosses, history);
    }

    public void Save()
    {
        Directory.CreateDirectory(directory);
        string temporary = Path.Combine(directory, $"boss-history.{Guid.NewGuid():N}.tmp");
        try
        {
            byte[] contents = JsonSerializer.SerializeToUtf8Bytes(Tracker.Kills, Json);
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            {
                stream.Write(contents); stream.Flush(true);
            }
            if (File.Exists(Pathname)) File.Replace(temporary, Pathname, Pathname + ".backup", true); else File.Move(temporary, Pathname);
        }
        finally
        {
            try { if (File.Exists(temporary)) File.Delete(temporary); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { CrashLog.Write("boss-history-cleanup", error); }
        }
    }
}
