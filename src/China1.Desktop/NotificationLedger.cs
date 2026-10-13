using System.Text.Json;
using System.IO;

namespace China1.Desktop;

internal sealed class NotificationLedger
{
    private readonly string path = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "China1", "notification-ledger.json");
    public HashSet<string> Load()
    {
        try
        {
            if (!File.Exists(path)) return [];
            return JsonSerializer.Deserialize<HashSet<string>>(File.ReadAllBytes(path)) ?? [];
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException) { return []; }
    }
    public void Save(ISet<string> values)
    {
        string? directory = System.IO.Path.GetDirectoryName(path); if (directory is null) return;
        Directory.CreateDirectory(directory);
        var retained = values.TakeLast(500).ToArray();
        string temporary = path + ".tmp";
        File.WriteAllBytes(temporary, JsonSerializer.SerializeToUtf8Bytes(retained));
        File.Move(temporary, path, true);
    }
}
