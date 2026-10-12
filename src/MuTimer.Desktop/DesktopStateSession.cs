using System;
using System.IO;
using System.Text.Json;

namespace MuTimer;

// Owns the native storage gate used by the Windows host. Browser acceptance alone
// does not establish that the active state can be saved.
public sealed class DesktopStateSession
{
    public string Path { get; }
    public LoadResult Initial { get; private set; }
    public JsonElement? Current { get; private set; }
    public bool Ready { get; private set; }
    public bool Blocked { get; private set; }
    public string? Error { get; private set; }
    public DesktopStateSession(string path)
    {
        Path = path; Initial = Storage.Load(path); Current = Initial.State;
        Blocked = Initial.Blocked; Error = Initial.Blocked ? Initial.Warning : null;
    }
    public void Reject(string message) { Ready = false; Blocked = true; Error = message; }
    public LoadResult Reload()
    {
        Ready = false; Initial = Storage.Load(Path); Current = Initial.State;
        Blocked = Initial.Blocked; Error = Initial.Blocked ? Initial.Warning : null; return Initial;
    }
    public JsonElement Backup() => Storage.LoadBackup(Path);
    public string? Accept(JsonElement state, bool fromBackup = false)
    {
        try
        {
            Storage.Validate(state);
            if (Blocked && !fromBackup) throw new InvalidDataException(Error ?? "Saved data has not been accepted.");
            string? archive = null;
            if (fromBackup) archive = Storage.ArchiveAndSave(Path, state);
            else if (File.Exists(Path) && Current is not null && JsonElement.DeepEquals(Current.Value, state)) Storage.VerifyWritable(Path, state);
            else Storage.Save(Path, state);
            Current = state.Clone(); Ready = true; Blocked = false; Error = null; return archive;
        }
        catch (Exception error) { Reject(error.Message); throw; }
    }
    public string StartFresh(JsonElement state)
    {
        if (!Blocked) throw new InvalidOperationException("A fresh start is available only while storage is blocked.");
        Storage.Validate(state);
        if (state.GetProperty("timers").GetArrayLength() != 0 || state.GetProperty("history").GetArrayLength() != 0)
            throw new InvalidDataException("A fresh start must not contain timer records.");
        try
        {
            string archive = Storage.ArchiveAndSave(Path, state);
            Current = state.Clone(); Ready = true; Blocked = false; Error = null; Initial = new(Current, null, false); return archive;
        }
        catch (Exception error) { Reject(error.Message); throw; }
    }
    public void Save(JsonElement state)
    {
        if (!Ready || Blocked) throw new InvalidDataException(Error ?? "Storage is not ready.");
        try { Storage.Save(Path, state); Current = state.Clone(); }
        catch (Exception error) { Reject(error.Message); throw; }
    }
}
