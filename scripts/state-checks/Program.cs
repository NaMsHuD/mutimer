using System.Text.Json;
using MuTimer;

var checks = new List<(string Name, Action Run)>();
var directory = Path.Combine(Path.GetTempPath(), "mutimer-checks-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(directory);
using var fixtureDoc = JsonDocument.Parse(File.ReadAllText(args.Length > 0 ? args[0] : "artifacts/UI-state.json"));
var fixture = fixtureDoc.RootElement.Clone();
checks.Add(("actual UI payload survives native save/restart", () => {
    var path = Path.Combine(directory, "state.json"); Storage.Save(path, fixture);
    var loaded = Storage.Load(path); Check(!loaded.Blocked && loaded.Warning is null && JsonElement.DeepEquals(fixture, loaded.State!.Value));
}));
checks.Add(("corrupt primary recovers backup and preserves damaged evidence", () => {
    var path = Path.Combine(directory, "state.json"); Storage.Save(path, fixture); File.WriteAllText(path, "{interrupted");
    var loaded = Storage.Load(path); Check(!loaded.Blocked && loaded.Warning is not null && JsonElement.DeepEquals(fixture, loaded.State!.Value));
    Check(File.ReadAllText(path) == "{interrupted"); Storage.Save(path, fixture);
    Check(Directory.GetFiles(directory, "state.json.corrupt-*").Any(file => File.ReadAllText(file) == "{interrupted"));
    Check(JsonElement.DeepEquals(fixture, JsonDocument.Parse(File.ReadAllText(path + ".bak")).RootElement));
}));
checks.Add(("both damaged state files remain unchanged", () => {
    var path = Path.Combine(directory, "broken.json"); File.WriteAllText(path, "broken-primary"); File.WriteAllText(path + ".bak", "broken-backup");
    Check(Storage.Load(path).Blocked); Check(File.ReadAllText(path) == "broken-primary" && File.ReadAllText(path + ".bak") == "broken-backup");
}));
checks.Add(("unsupported or oversized schema version is handled without data loss", () => {
    var path = Path.Combine(directory, "bad-version.json"); var raw = "{\"schemaVersion\":99999999999999999,\"timers\":[],\"history\":[],\"settings\":{}}";
    File.WriteAllText(path, raw); Check(Storage.Load(path).Blocked); Check(File.ReadAllText(path) == raw);
}));
checks.Add(("fresh install has no seeded observations", () => {
    var result = Storage.Load(Path.Combine(directory, "missing.json")); Check(result.State is null && !result.Blocked && result.Warning is null);
}));
checks.Add(("window and interval reminders trigger; daily unknown never triggers", () => {
    var future = fixture.GetProperty("timers").EnumerateArray().Where(timer => timer.GetProperty("alertAt").ValueKind == JsonValueKind.Number).Select(timer => timer.GetProperty("alertAt").GetInt64()).Max() + 1000;
    var due = Storage.Due(fixture, future, new());
    Check(due.Count == fixture.GetProperty("timers").EnumerateArray().Count(timer => timer.GetProperty("alertAt").ValueKind == JsonValueKind.Number));
    Check(due.All(timer => timer.GetProperty("rule").GetProperty("kind").GetString() != "daily"));
}));
checks.Add(("delivered reminder identities survive restart and lead changes", () => {
    var path = Path.Combine(directory, "alerts.json"); var due = Storage.Due(fixture, 253402300799000, new());
    var keys = due.Select(timer => timer.GetProperty("eventId").GetString()!).ToHashSet(); Storage.SaveAlerts(path, keys);
    var restarted = Storage.LoadAlerts(path); Check(!restarted.Blocked && restarted.Keys.SetEquals(keys));
    Check(Storage.Due(fixture, 253402300799000, restarted.Keys).Count == 0);
    var changed = JsonSerializer.Deserialize<System.Text.Json.Nodes.JsonObject>(fixture.GetRawText())!;
    changed["settings"]!["leadSeconds"] = 60;
    using var changedDoc = JsonDocument.Parse(changed.ToJsonString()); Check(Storage.Due(changedDoc.RootElement, 253402300799000, restarted.Keys).Count == 0);
}));
checks.Add(("corrupt reminder backup alone blocks repeats", () => {
    var path = Path.Combine(directory, "lost-alerts.json"); File.WriteAllText(path + ".bak", "unreadable");
    Check(Storage.LoadAlerts(path).Blocked); Check(File.ReadAllText(path + ".bak") == "unreadable");
}));
var failed = 0;
checks.Add(("desktop startup persists accepted state before allowing observation", () => {
    var path = Path.Combine(directory, "fresh-session.json"); var session = new DesktopStateSession(path);
    Check(!session.Ready && !session.Blocked); session.Accept(fixture);
    Check(session.Ready && !session.Blocked && File.Exists(path));
    Check(JsonElement.DeepEquals(Storage.Load(path).State!.Value, fixture));
}));
checks.Add(("unchanged startup verifies writes without replacing the previous backup", () => {
    var path = Path.Combine(directory, "unchanged-session.json"); Storage.Save(path, fixture);
    File.WriteAllText(path + ".bak", "previous-backup-evidence");
    new DesktopStateSession(path).Accept(fixture);
    Check(File.ReadAllText(path + ".bak") == "previous-backup-evidence");
    Check(!Directory.GetFiles(directory, "*.write-check-*.tmp").Any());
}));
checks.Add(("bad files stay untouched until explicit archive recovery", () => {
    var path = Path.Combine(directory, "recover-session.json"); File.WriteAllText(path, "bad-primary"); File.WriteAllText(path + ".bak", "bad-backup");
    var session = new DesktopStateSession(path); Check(session.Blocked && !session.Ready);
    try { session.Accept(fixture); throw new Exception("Rejected state was accepted"); } catch (InvalidDataException) { }
    Check(File.ReadAllText(path) == "bad-primary" && File.ReadAllText(path + ".bak") == "bad-backup");
    var empty = JsonSerializer.Deserialize<System.Text.Json.Nodes.JsonObject>(fixture.GetRawText())!;
    empty["timers"] = new System.Text.Json.Nodes.JsonArray(); empty["history"] = new System.Text.Json.Nodes.JsonArray();
    var archive = session.StartFresh(JsonSerializer.SerializeToElement(empty));
    Check(session.Ready && !session.Blocked && File.ReadAllText(Path.Combine(archive, Path.GetFileName(path))) == "bad-primary");
    Check(File.ReadAllText(Path.Combine(archive, Path.GetFileName(path) + ".bak")) == "bad-backup");
    Check(Storage.Load(path).State!.Value.GetProperty("timers").GetArrayLength() == 0);
    Check(Storage.LoadBackup(path).GetProperty("timers").GetArrayLength() == 0);
}));
checks.Add(("backup recovery preserves semantically rejected primary and backup", () => {
    var path = Path.Combine(directory, "backup-session.json");
    File.WriteAllText(path, "{\"schemaVersion\":2,\"timers\":[],\"history\":[],\"settings\":{}}");
    File.WriteAllText(path + ".bak", fixture.GetRawText());
    var original = File.ReadAllText(path); var session = new DesktopStateSession(path);
    session.Reject("Invalid saved settings."); var backup = session.Backup();
    var archive = session.Accept(backup, fromBackup: true)!;
    Check(session.Ready && !session.Blocked && JsonElement.DeepEquals(Storage.Load(path).State!.Value, fixture));
    Check(File.ReadAllText(Path.Combine(archive, Path.GetFileName(path))) == original);
    Check(JsonElement.DeepEquals(Storage.LoadBackup(path), fixture));
    Check(JsonElement.DeepEquals(JsonDocument.Parse(File.ReadAllText(Path.Combine(archive, Path.GetFileName(path) + ".bak"))).RootElement, fixture));
}));
checks.Add(("failed initial save blocks the watcher with the underlying error", () => {
    var path = Path.Combine(directory, "state-path-is-directory"); Directory.CreateDirectory(path);
    var session = new DesktopStateSession(path);
    try { session.Accept(fixture); throw new Exception("Directory replaced by state file"); } catch (IOException) { }
    Check(session.Blocked && !session.Ready && !string.IsNullOrWhiteSpace(session.Error) && Directory.Exists(path));
}));
checks.Add(("unreadable backup does not replace current state", () => {
    var path = Path.Combine(directory, "missing-backup.json"); File.WriteAllText(path, "original");
    var session = new DesktopStateSession(path);
    try { session.Backup(); throw new Exception("Missing backup accepted"); } catch (InvalidDataException) { }
    Check(File.ReadAllText(path) == "original" && !session.Ready);
}));
try {
    foreach (var (name, run) in checks) {
        try { run(); Console.WriteLine("PASS " + name); }
        catch (Exception error) { failed++; Console.Error.WriteLine("FAIL " + name + ": " + error.Message); }
    }
    Console.WriteLine($"{checks.Count - failed}/{checks.Count} passed.");
} finally { Directory.Delete(directory, true); }
return failed == 0 ? 0 : 1;
static void Check(bool condition) { if (!condition) throw new Exception("Expected behavior was not observed."); }
