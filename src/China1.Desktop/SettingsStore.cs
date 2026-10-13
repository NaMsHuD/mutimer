using System.Text.Json;
using System.IO;
using China1.Core;

namespace China1.Desktop;

internal sealed class SettingsStore
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    private readonly string directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "China1");
    private string Pathname => Path.Combine(directory, "settings.json");

    public China1Settings Load()
    {
        try
        {
            if (!File.Exists(Pathname)) return new China1Settings().Validate();
            return (JsonSerializer.Deserialize<China1Settings>(File.ReadAllBytes(Pathname), Json) ?? new()).Validate();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            CrashLog.Write("settings-load", error);
            ArchiveBroken();
            return new China1Settings().Validate();
        }
    }

    public void Save(China1Settings settings)
    {
        Directory.CreateDirectory(directory);
        string temporary = System.IO.Path.Combine(directory, $"settings.{Guid.NewGuid():N}.tmp");
        try
        {
            byte[] contents = JsonSerializer.SerializeToUtf8Bytes(settings.Validate(), Json);
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            {
                stream.Write(contents);
                stream.Flush(true);
            }
            if (File.Exists(Pathname)) File.Replace(temporary, Pathname, Pathname + ".backup", true);
            else File.Move(temporary, Pathname);
        }
        finally { try { if (File.Exists(temporary)) File.Delete(temporary); } catch (Exception error) when (error is IOException or UnauthorizedAccessException) { CrashLog.Write("settings-cleanup", error); } }
    }

    private void ArchiveBroken()
    {
        try
        {
            if (!File.Exists(Pathname)) return;
            Directory.CreateDirectory(directory);
            File.Move(Pathname, System.IO.Path.Combine(directory, $"settings.invalid.{DateTimeOffset.UtcNow:yyyyMMddHHmmss}.json"));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
    }
}
