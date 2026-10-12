using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace MuTimer;

// Read-only adapter for MuMain's optional local developer socket.
public sealed class ControlSocketClient : IDisposable
{
    private const int MaximumFrameBytes = 1024 * 1024;
    private readonly Socket socket = new(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
    private readonly byte[] buffer = new byte[8192];
    private NetworkStream? stream;
    private int offset, count, requestId;
    private long cursor;
    private readonly Action<object> publish;
    public ControlSocketClient(Action<object> publish) => this.publish = publish;

    public async Task RunAsync(string path, CancellationToken cancellation)
    {
        if (!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\", StringComparison.Ordinal) || Encoding.UTF8.GetByteCount(path) > 104)
            throw new InvalidDataException("Use a short, absolute local socket path (at most 104 UTF-8 bytes).");
        using (var timeout = Timeout(cancellation)) await socket.ConnectAsync(new UnixDomainSocketEndPoint(path), timeout.Token);
        stream = new NetworkStream(socket, ownsSocket: false);
        var ping = await Request("ping", null, cancellation);
        publish(new { type = "clientStatus", status = "connecting", message = "Client found; initializing observations.", build = Text(ping, "build"), commit = Text(ping, "commit") });
        // Prime the registry, then discard earlier ring events. Never replay kills at connection time.
        publish(new { type = "clientSnapshot", payload = Snapshot(await Request("state", null, cancellation)), initial = true });
        var prime = await Request("events", 0, cancellation);
        cursor = prime.GetProperty("last_seq").GetInt64();
        if (cursor < 0 || cursor > int.MaxValue) throw new InvalidDataException("Unsupported client event sequence range.");
        publish(new { type = "clientStatus", status = "connected", message = "Client connected · local view coverage only" });
        while (!cancellation.IsCancellationRequested)
        {
            await Task.Delay(750, cancellation);
            var batch = await Request("events", cursor, cancellation);
            var last = batch.GetProperty("last_seq").GetInt64();
            var filtered = new List<JsonElement>();
            long expected = cursor + 1;
            foreach (var item in batch.GetProperty("events").EnumerateArray())
            {
                if (item.GetProperty("seq").GetInt64() != expected++) throw new InvalidDataException("Event coverage was interrupted or the client ring overflowed. Reconnect to resume; missed kills are unknown.");
                var name = Text(item, "event");
                if (name is "killed" or "view_enter" or "view_leave" or "map" or "scene" or "disconnect") filtered.Add(FilterEvent(item, name));
            }
            if (last != expected - 1 || last > int.MaxValue) throw new InvalidDataException("The client event sequence reset or exceeded its query range. Reconnect to resume.");
            publish(new { type = "clientEvents", payload = new { events = filtered, last_seq = last } });
            cursor = last;
            publish(new { type = "clientSnapshot", payload = Snapshot(await Request("state", null, cancellation)), initial = false });
        }
    }
    private static JsonElement FilterEvent(JsonElement item, string name)
    {
        var result = new Dictionary<string, object?> { ["seq"] = item.GetProperty("seq").GetInt64(), ["event"] = name, ["time"] = Text(item, "time") };
        foreach (var field in new[] { "victim", "object", "map", "map_name", "scene", "position" })
            if (item.TryGetProperty(field, out var value)) result[field] = value.Clone();
        return JsonSerializer.SerializeToElement(result);
    }
    private static object Snapshot(JsonElement state)
    {
        var nearby = new List<JsonElement>();
        if (state.TryGetProperty("nearby", out var objects))
            foreach (var item in objects.EnumerateArray()) if (Text(item, "kind") == "monster")
            {
                var fields = new Dictionary<string, object?>();
                foreach (var name in new[] { "id", "kind", "name", "position", "alive", "pixel" })
                    if (item.TryGetProperty(name, out var value)) fields[name] = value.Clone();
                nearby.Add(JsonSerializer.SerializeToElement(fields));
            }
        return new { scene = Text(state, "scene"), map = state.TryGetProperty("map", out var map) ? map.Clone() : (JsonElement?)null,
            map_name = Text(state, "map_name"), nearby };
    }
    private async Task<JsonElement> Request(string command, long? since, CancellationToken cancellation)
    {
        if (command is not ("ping" or "state" or "events")) throw new InvalidOperationException("Only read-only client commands are supported.");
        using var timeout = Timeout(cancellation);
        var id = (++requestId).ToString(System.Globalization.CultureInfo.InvariantCulture);
        var message = new Dictionary<string, object?> { ["cmd"] = command, ["id"] = id };
        if (since.HasValue) message["since"] = since.Value;
        await stream!.WriteAsync(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message) + "\n"), timeout.Token);
        using var response = JsonDocument.Parse(await Line(timeout.Token), new JsonDocumentOptions { MaxDepth = 48 });
        var root = response.RootElement;
        if (Text(root, "id") != id) throw new InvalidDataException("Client response did not match its request.");
        if (!root.GetProperty("ok").GetBoolean()) throw new InvalidDataException("Client query failed: " + Text(root, "error"));
        return root.GetProperty("result").Clone();
    }
    private async Task<byte[]> Line(CancellationToken cancellation)
    {
        using var line = new MemoryStream();
        while (true)
        {
            if (offset == count)
            {
                count = await stream!.ReadAsync(buffer, cancellation); offset = 0;
                if (count == 0) throw new EndOfStreamException("Client disconnected; event coverage stopped.");
            }
            int end = offset;
            while (end < count && buffer[end] != (byte)'\n') end++;
            int length = end - offset;
            if (line.Length + length > MaximumFrameBytes) throw new InvalidDataException("Client response exceeded the supported frame size.");
            line.Write(buffer, offset, length); offset = end;
            if (end < count) { offset++; return line.ToArray(); }
        }
    }
    private static CancellationTokenSource Timeout(CancellationToken cancellation)
    {
        var source = CancellationTokenSource.CreateLinkedTokenSource(cancellation); source.CancelAfter(TimeSpan.FromSeconds(5)); return source;
    }
    private static string Text(JsonElement element, string name) => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : "";
    public void Dispose() { stream?.Dispose(); socket.Dispose(); }
}
