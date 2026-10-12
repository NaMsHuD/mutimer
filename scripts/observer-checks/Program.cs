using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using MuTimer;

static void Check(bool condition, string name) { if (!condition) throw new Exception(name); }
async Task<List<JsonElement>> Exchange(string mode)
{
    string path = "/tmp/mutimer-" + Guid.NewGuid().ToString("N") + ".sock";
    using var listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
    listener.Bind(new UnixDomainSocketEndPoint(path)); listener.Listen(1);
    using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(12));
    var output = new ConcurrentQueue<JsonElement>();
    var server = Task.Run(async () => {
        using var peer = await listener.AcceptAsync(stop.Token);
        using var stream = new NetworkStream(peer);
        using var reader = new StreamReader(stream, Encoding.UTF8, false, leaveOpen: true);
        while (!stop.IsCancellationRequested)
        {
            string? line = await reader.ReadLineAsync(stop.Token); if (line is null) break;
            using var doc = JsonDocument.Parse(line); var request = doc.RootElement;
            string command = request.GetProperty("cmd").GetString()!;
            Check(command is "ping" or "state" or "events", "No client input commands");
            object result = command switch {
                "ping" => new { build = "fixture", commit = "test", scene = "world" },
                "state" => new { scene = "world", map = 1, map_name = "Dungeon", account = "PRIVATE_ACCOUNT", inventory = "PRIVATE_INVENTORY", nearby = new object[] {
                    new { id = 8, kind = "monster", name = "Ancient Lord (E)", position = new[]{110,90}, alive = true, pixel = new { x = 250, y = 100 } },
                    new { id = 7, kind = "player", name = "PRIVATE_PLAYER" }
                } },
                "events" when request.GetProperty("since").GetInt64() == 0 => new { last_seq = 1, events = new object[]{new {seq=1,@event="killed",time="2026-10-12T10:00:00Z",victim=new {id=99,kind="monster",name="OLD_KILL"}}} },
                _ => new { last_seq = mode == "gap" ? 4 : 3, events = new object[] {
                    new { seq = mode == "gap" ? 3 : 2, @event = "chat", text = "PRIVATE_CHAT" },
                    new { seq = mode == "gap" ? 4 : 3, @event = "killed", time = "2026-10-12T10:01:00Z", victim = new { id=8,kind="monster",name="Ancient Lord (E)",position=new[]{110,90} } }
                } }
            };
            var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new {ok=true,id=mode=="id" ? "wrong" : request.GetProperty("id").GetString(),result})+"\n");
            if (mode == "size") bytes = Encoding.UTF8.GetBytes(new string('x', 1024*1024+1)+"\n");
            // Force real NDJSON fragmentation across multiple socket reads.
            await stream.WriteAsync(bytes.AsMemory(0, Math.Min(7, bytes.Length)), stop.Token);
            await Task.Yield(); await stream.WriteAsync(bytes.AsMemory(Math.Min(7, bytes.Length)), stop.Token);
        }
    });
    using var client = new ControlSocketClient(value => {
        var item = JsonSerializer.SerializeToElement(value); output.Enqueue(item);
        if (item.GetProperty("type").GetString() == "clientSnapshot" && !item.GetProperty("initial").GetBoolean()) stop.Cancel();
    });
    Exception? failure = null;
    try { await client.RunAsync(path, stop.Token); }
    catch (OperationCanceledException) when (mode == "normal" && stop.IsCancellationRequested) { }
    catch (Exception error) { failure = error; }
    finally { stop.Cancel(); client.Dispose(); try { await server; } catch (OperationCanceledException) {} catch (IOException) {} catch (SocketException) {} File.Delete(path); }
    if (mode == "normal") Check(failure is null, "Successful socket roundtrip");
    else Check(failure is InvalidDataException, "Reject malformed protocol: " + mode);
    return output.ToList();
}
var messages = await Exchange("normal");
var encoded = JsonSerializer.Serialize(messages);
Check(!encoded.Contains("PRIVATE_") && !encoded.Contains("OLD_KILL"), "Discard personal data and pre-connection events");
var batch = messages.Single(item => item.GetProperty("type").GetString()=="clientEvents");
Check(batch.GetProperty("payload").GetProperty("events").GetArrayLength()==1, "Keep confirmed kill, discard chat");
Check(messages.Count(item => item.GetProperty("type").GetString()=="clientSnapshot")==2, "Initial and live snapshots");
await Exchange("gap"); await Exchange("id"); await Exchange("size");
using (var client = new ControlSocketClient(_ => {})) {
    try { await client.RunAsync("relative.sock", CancellationToken.None); throw new Exception("Relative path accepted"); }
    catch (InvalidDataException) { }
}
if (args.Length > 0) {
    using var document = JsonDocument.Parse(File.ReadAllText(args[0]));
    Check(document.RootElement.GetProperty("history").EnumerateArray().Any(item => item.GetProperty("type").GetString() == "clientKill"), "Real renderer client death fixture");
    var path = Path.Combine(Path.GetTempPath(), "mutimer-observer-state-"+Guid.NewGuid().ToString("N")+".json");
    try { Storage.Save(path, document.RootElement); var restored = Storage.Load(path); Check(!restored.Blocked && JsonElement.DeepEquals(restored.State!.Value, document.RootElement), "Automatic history, favorites and review survive native persistence"); }
    finally { File.Delete(path); File.Delete(path+".bak"); }
}
Console.WriteLine("Observer transport checks passed: real sockets, framing, startup discard, privacy filtering, gaps, response IDs, frame limit and paths.");
