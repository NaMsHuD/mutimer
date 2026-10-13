using System.IO;

namespace China1.Desktop;

internal static class CrashLog
{
    private static readonly object Gate = new();
    private static readonly string DirectoryPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "China1");
    public static string Pathname => Path.Combine(DirectoryPath, "china1.log");

    public static void Write(string area, Exception error)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(DirectoryPath);
                File.AppendAllText(Pathname, $"{DateTimeOffset.UtcNow:O}\t{area}\t{error}\n");
            }
        }
        catch (Exception logError) when (logError is IOException or UnauthorizedAccessException or NotSupportedException) { }
    }
}
