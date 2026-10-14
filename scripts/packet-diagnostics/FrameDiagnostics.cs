using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;

namespace MuTimer.PacketDiagnostics;

internal sealed record Frame(long Sequence, DateTimeOffset Utc, uint Thread, string ReturnAddress, int Length, string Header, string Opcode, uint Flags, string? Hex, double PauseUs);

internal sealed class FrameDiagnostics : IDisposable
{
    private readonly BlockingCollection<Frame> queue;
    private readonly Task writer;
    private readonly HashSet<byte> payloadOpcodes;
    public readonly SortedDictionary<string, long> OpcodeCounts = new();
    public readonly SortedDictionary<string, long> HeaderCounts = new();
    public readonly SortedDictionary<string, long> ReturnAddressCounts = new();
    public readonly SortedDictionary<string,long> ReadFailureReasons=new();
    public readonly List<object> ReadFailureExamples=new();
    public long Seen, Valid, ReadFailures, InvalidFrames, QueueDrops, Saved;
    public double TotalPauseUs, MaxPauseUs;
    public volatile Exception? WriterError;

    public FrameDiagnostics(string path, IEnumerable<byte> payloadOpcodes, int capacity = 4096, bool startWriter = true)
    {
        this.payloadOpcodes = new(payloadOpcodes);
        queue = new(capacity);
        writer = startWriter ? Task.Run(() =>
        {
            try
            {
                using var output = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read));
                var flush=Stopwatch.StartNew();
                while(!queue.IsCompleted)
                {
                    if(queue.TryTake(out var frame,250)){output.WriteLine(JsonSerializer.Serialize(frame));Interlocked.Increment(ref Saved);}
                    if(flush.Elapsed.TotalSeconds>=1){output.Flush();flush.Restart();}
                }
            }
            catch (Exception error) { WriterError = error; }
        }) : Task.CompletedTask;
    }

    // Count EVERY handoff, including frames that could not be copied or persisted.
    public void Observe(uint thread, uint opcode, uint flags, byte[]? bytes, double pauseUs, uint returnAddress = 0, bool includeAllPayload = false)
    {
        long sequence = ++Seen;
        TotalPauseUs += pauseUs; MaxPauseUs = Math.Max(MaxPauseUs, pauseUs);
        if (bytes is null) { ReadFailures++; return; }
        if (!TryParse(bytes, opcode, out byte header, out byte parsedOpcode)) { InvalidFrames++; return; }
        Valid++;
        string key = parsedOpcode.ToString("X2"), headerKey = header.ToString("X2");
        OpcodeCounts[key] = OpcodeCounts.GetValueOrDefault(key) + 1;
        HeaderCounts[headerKey] = HeaderCounts.GetValueOrDefault(headerKey) + 1;
        string source = returnAddress.ToString("X8");
        ReturnAddressCounts[source] = ReturnAddressCounts.GetValueOrDefault(source) + 1;
        var frame = new Frame(sequence, DateTimeOffset.UtcNow, thread, source, bytes.Length, headerKey, key, flags,
            includeAllPayload || payloadOpcodes.Contains(parsedOpcode) ? Convert.ToHexString(bytes) : null, pauseUs);
        if (!queue.TryAdd(frame)) QueueDrops++;
    }

    public static bool TryParse(ReadOnlySpan<byte> bytes, uint suppliedOpcode, out byte header, out byte opcode)
    {
        header = opcode = 0;
        if (bytes.Length < 3 || bytes.Length > 65535) return false;
        header = bytes[0]; int length, offset;
        if (header == 0xC1) { length = bytes[1]; offset = 2; }
        else if (header == 0xC2 && bytes.Length >= 4) { length = (bytes[1] << 8) | bytes[2]; offset = 3; }
        else return false; // Encoded C3/C4 must not be mislabeled as decoded.
        if (length != bytes.Length || length <= offset) return false;
        opcode = bytes[offset]; return suppliedOpcode == opcode;
    }

    public void Dispose() { queue.CompleteAdding(); writer.GetAwaiter().GetResult(); queue.Dispose(); }
    public void RecordCopyFailure(uint opcode,uint returnAddress,uint stack,uint pointer,uint length,Exception error)
    {
        string reason=error is System.ComponentModel.Win32Exception win?"Win32:"+win.NativeErrorCode:error.GetType().Name;
        ReadFailureReasons[reason]=ReadFailureReasons.GetValueOrDefault(reason)+1;
        if(ReadFailureExamples.Count<16)ReadFailureExamples.Add(new{opcode=opcode.ToString("X2"),returnAddress=returnAddress.ToString("X8"),stack=stack.ToString("X8"),pointer=pointer.ToString("X8"),length,error=error.Message,reason});
    }
}
