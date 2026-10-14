using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MuTimer.PacketDiagnostics;
using static MuTimer.PacketDiagnostics.Native;


if (args.Length == 1 && args[0] == "--self-test") { SelfTest.Run(); return 0; }
if (PlayerTestPreparation.TryRun(args, out int preparationExit)) return preparationExit;
if (args.Length == 1 && args[0] == "--list")
{
    foreach (var client in Process.GetProcessesByName("Main"))
    {
        using (client)
        {
            nint process = OpenProcess(0x1010, false, client.Id);
            try
            {
                Check(process != 0, "OpenProcess");
                uint hero = U32(Read(process, 0x077c8a44, 4), 0);
                byte[] character = Read(process, hero, 0x31b);
                Console.WriteLine(JsonSerializer.Serialize(new { pid = client.Id, name = Encoding.ASCII.GetString(character, 0x4a, 32).Split('\0')[0], key = BitConverter.ToUInt16(character, 0x7a), keyOffset = "7A (verified 0069E660 lookup)", scene = U32(Read(process, 0x009f0100, 4), 0), map = U32(Read(process, 0x009eff2c, 4), 0) }));
            }
            catch (Exception error) { Console.WriteLine(JsonSerializer.Serialize(new { pid = client.Id, error = error.Message })); }
            finally { if (process != 0) CloseHandle(process); }
        }
    }
    return 0;
}
string? Option(string name) { int index = Array.IndexOf(args, name); return index >= 0 && index + 1 < args.Length ? args[index + 1] : null; }
bool live=args.Contains("--arm-decoded-receive"),fixture=args.Contains("--fixture-receive");
if (live==fixture || !int.TryParse(Option("--pid"), out int pid) || pid <= 0 || Option("--out") is not string output)
{
    Console.WriteLine("Receive/combat diagnostic (opt in):\n  --list\n  --self-test\n  --fixture-receive --pid FIXTURE_PID --fixture-address HEX --seconds 6 --out NEW_DIRECTORY\n  --arm-decoded-receive --preparation TEST_DIRECTORY --stage revalidate --pid PID --seconds 5 --out NEW_DIRECTORY\n  --arm-decoded-receive --preparation TEST_DIRECTORY --stage capture --validated-capture SHORT_CAPTURE_DIRECTORY --pid PID --seconds 3600 --out NEW_DIRECTORY [--all-world-payloads]\nCreates packet, combat and watcher logs; stop by creating stop.request in the capture directory. Exact build and a healthy short revalidation required before long capture.");
    return args.Length == 0 ? 0 : 2;
}
string stage=live?Option("--stage")??"missing":"fixture";
int seconds = int.TryParse(Option("--seconds"), out int duration) ? duration : stage=="revalidate"?5:live?3600:33;
uint handoff = live?0x00671390:Convert.ToUInt32(Option("--fixture-address") ?? throw new ArgumentException("--fixture-address HEX is required"), 16);
if (seconds < 1 || seconds > (live?3600:300)) throw new ArgumentOutOfRangeException("--seconds");
PlayerSnapshot? liveSnapshot=null;
if(live)
{
    try{liveSnapshot=LiveCaptureGuard.Validate(pid,Option("--preparation")??throw new ArgumentException("--preparation is required"),stage,seconds,Option("--validated-capture"));}
    catch(Exception error){Console.Error.WriteLine(error.Message);return 2;}
}
var payloadOpcodes = (Option("--payload-opcodes") ?? "DC,17,F7").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(x => Convert.ToByte(x, 16)).ToArray();
output = Path.GetFullPath(output);
if (Directory.Exists(output)) throw new IOException("Output directory already exists; use a new capture directory.");
nint game = OpenProcess(0x1010, false, pid); Check(game != 0, "OpenProcess receive diagnostic");
var threads = new Dictionary<uint, (nint Handle, uint Dr0, uint Dr6, uint Dr7)>();
bool attached = false, exited = false, cancelled = false;
bool initialBreakpoint = true;
string? failure = null; int restoreFailures = 0, threadCoverageFailures = 0; long debugEvents = 0, firstChanceExceptions = 0;
var exceptionCounts = new SortedDictionary<string, long>();
long shutdownEvents = 0, shutdownOwnedTraps = 0;
long highAddressFrameCopies=0;
FrameDiagnostics? diagnostic = null;
SessionRecorder? combatLog=null;
bool targetHealthy=false;
double lastProgress=0;
DateTimeOffset started = DateTimeOffset.UtcNow; var elapsed = new Stopwatch();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cancelled = true; };
void Arm(uint tid, nint handle)
{
    // Keep our own thread handle: Windows may close the event handle on exit/detach.
    Check(DuplicateHandle(-1, handle, -1, out nint ownedHandle, 0, false, 2), "Duplicate debugger thread handle");
    handle = ownedHandle;
    try
    {
    byte[] context = Context(handle); uint dr7 = U32(context, 24);
    if ((dr7 & 0xff) != 0) throw new InvalidOperationException($"Thread {tid} already has hardware breakpoints; capture refused.");
    var old = (handle, U32(context, 4), U32(context, 20), dr7);
    Put(context, 0, 0x10010); Put(context, 4, handoff); Put(context, 20, 0); Put(context, 24, (dr7 & ~0x000f0003u) | 1);
    Check(Wow64SetThreadContext(handle, context), "Arm receive hardware breakpoint");
    threads.Add(tid, old);
    }
    catch { CloseHandle(ownedHandle); throw; }
}
try
{
    var pathBuffer = new StringBuilder(32768); uint pathLength = 32768;
    Check(QueryFullProcessImageName(game, 0, pathBuffer, ref pathLength), "Query process path");
    string path = pathBuffer.ToString();
    string fixturePath = Path.GetFullPath("artifacts/native-fixture/PacketDiagnosticFixture.exe");
    string fixtureHashPath = Path.GetFullPath("artifacts/native-fixture/fixture.sha256");
    if(fixture)
    {
    if (!path.Equals(fixturePath, StringComparison.OrdinalIgnoreCase) || !File.Exists(fixtureHashPath)) throw new InvalidDataException("Only the local diagnostic fixture can be debugged in fixture mode.");
    using (var image = File.OpenRead(path))
        if (!Convert.ToHexString(SHA256.HashData(image)).Equals(File.ReadAllText(fixtureHashPath).Trim(), StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Fixture hash differs.");
    if (Read(game, handoff, 1)[0] != 0xc3) throw new InvalidDataException("Fixture native stub differs.");
    }
    else
    {
        using var image=File.OpenRead(path);
        if(!Convert.ToHexString(SHA256.HashData(image)).Equals(liveSnapshot!.Sha256,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Live executable changed during preflight.");
        if(!Read(game,handoff,16).AsSpan().SequenceEqual(Convert.FromHexString("558BEC6AFF68680C8A0064A100000000")))throw new InvalidDataException("Loaded dispatcher entry differs.");
    }
    Check(IsWow64Process(game, out bool wow64), "Check fixture architecture");
    if (!wow64) throw new InvalidDataException("Fixture must be x86.");
    Directory.CreateDirectory(output);
    File.WriteAllText(Path.Combine(output, "session.json"), JsonSerializer.Serialize(new { pid, path, fixture, stage,sha256=liveSnapshot?.Sha256,heroId=liveSnapshot?.HeroId,heroName=liveSnapshot?.Name, breakpoint = handoff.ToString("X8"), seconds, payloadOpcodes = payloadOpcodes.Select(x => x.ToString("X2")),allWorldPayloads=args.Contains("--all-world-payloads"), started,expectedEnd=started.AddSeconds(seconds), direction = "receive-only", method = "hardware-execution-breakpoint with parallel read-only combat observer", attackerIdentity = "unproven" }, new JsonSerializerOptions { WriteIndented = true }));
    diagnostic = new(Path.Combine(output, "frames.jsonl"), payloadOpcodes);
    Check(DebugActiveProcess(pid), "DebugActiveProcess"); attached = true;
    Check(DebugSetProcessKillOnExit(false), "Preserve game when diagnostic exits");
    if(live)combatLog=new(pid,output);
    elapsed.Start(); Console.WriteLine($"ATTACHED PID {pid}: {seconds}s decoded receive capture -> {output}");
    var debugEvent = new byte[176];
    while (!cancelled && elapsed.Elapsed.TotalSeconds < seconds && !exited)
    {
        if (diagnostic.WriterError is Exception writerError) throw new IOException("Capture writer failed", writerError);
        if(combatLog?.Error is Exception combatError)throw new IOException("Combat observation/logging failed",combatError);
        if(File.Exists(Path.Combine(output,"stop.request"))){cancelled=true;break;}
        if(elapsed.Elapsed.TotalSeconds-lastProgress>=60)
        {
            lastProgress=elapsed.Elapsed.TotalSeconds;
            var progress=new{utc=DateTimeOffset.UtcNow,elapsedSeconds=lastProgress,remainingSeconds=Math.Max(0,seconds-lastProgress),validFrames=diagnostic.Valid,savedFrames=Interlocked.Read(ref diagnostic.Saved),highAddressFrameCopies,readFailures=diagnostic.ReadFailures,readFailureReasons=diagnostic.ReadFailureReasons,invalidFrames=diagnostic.InvalidFrames,queueDrops=diagnostic.QueueDrops,opcodeCounts=diagnostic.OpcodeCounts,combat=combatLog?.Summary()};
            string progressJson=JsonSerializer.Serialize(progress);
            File.AppendAllText(Path.Combine(output,"progress.jsonl"),progressJson+Environment.NewLine);
            File.WriteAllText(Path.Combine(output,"progress.json"),progressJson);
            Console.WriteLine(progressJson);
        }
        if (!WaitForDebugEventEx(debugEvent, 100))
        {
            int error = Marshal.GetLastWin32Error(); if (error == 121) continue;
            throw new Win32Exception(error, "WaitForDebugEventEx");
        }
        debugEvents++;
        uint code = U32(debugEvent, 0), eventPid = U32(debugEvent, 4), tid = U32(debugEvent, 8), status = 0x10002;
        try
        {
            // x64 DEBUG_EVENT union begins at offset 16; handles here are debugger-owned.
            if (code == 3) { nint file = Pointer(debugEvent, 16); if (file != 0) CloseHandle(file); Arm(tid, Pointer(debugEvent, 32)); }
            else if (code == 2) Arm(tid, Pointer(debugEvent, 16));
            else if (code == 4) { if (threads.Remove(tid, out var endedThread)) CloseHandle(endedThread.Handle); }
            else if (code == 5) exited = true;
            else if (code == 6) { nint file = Pointer(debugEvent, 16); if (file != 0) CloseHandle(file); }
            else if (code == 1)
            {
                status = 0x80010001; uint exception = U32(debugEvent, 16);
                string exceptionKey = exception.ToString("X8"); exceptionCounts[exceptionKey] = exceptionCounts.GetValueOrDefault(exceptionKey) + 1;
                if (exception is 0x80000003 or 0x4000001f && initialBreakpoint) { initialBreakpoint = false; status = 0x10002; }
                else if (exception is 0x80000004 or 0x4000001e && (ulong)Pointer(debugEvent, 32) == handoff && threads.TryGetValue(tid, out var thread))
                {
                    // This is OUR trap. Consume it even if capture/context processing fails;
                    // forwarding it into an unaware application would crash that application.
                    status = 0x10002;
                    byte[] context = Context(thread.Handle);
                    if (U32(context, 184) != handoff || U32(context, 4) != handoff || (U32(context, 20) & 1) == 0)
                        throw new InvalidDataException("Owned breakpoint context mismatch; stop and restore the fixture.");
                    {
                        long begin = Stopwatch.GetTimestamp(); byte[]? frame = null; uint opcode = 0, flags = 0, returnAddress = 0,pointer=0,length=0,stackAddress=U32(context,196);
                        try
                        {
                            byte[] stack = Read(game, stackAddress, 20);
                            returnAddress = U32(stack, 0); opcode = U32(stack, 4); pointer = U32(stack, 8);length = U32(stack, 12); flags = U32(stack, 16);
                            if (length is < 3 or > 65535) frame = Array.Empty<byte>();
                            else {frame = Read(game, pointer, (int)length);if(pointer>=0x80000000||stackAddress>=0x80000000)highAddressFrameCopies++;}
                        }
                        catch (Exception error) when (error is Win32Exception or InvalidDataException) { diagnostic.RecordCopyFailure(opcode,returnAddress,stackAddress,pointer,length,error); }
                        // RF skips this execution breakpoint once, preserving all game instructions.
                        Put(context, 0, 0x10011); Put(context, 20, 0); Put(context, 192, U32(context, 192) | 0x10000);
                        Check(Wow64SetThreadContext(thread.Handle, context), "Resume receive handoff");
                        bool allWorldPayload=args.Contains("--all-world-payloads")&&(!live||U32(Read(game,0x009f0100,4),0)==5);
                        diagnostic.Observe(tid, opcode, flags, frame, Stopwatch.GetElapsedTime(begin).TotalMicroseconds, returnAddress,allWorldPayload);
                        status = 0x10002;
                        if (fixture&&int.TryParse(Option("--fixture-fail-after"), out int failAfter) && diagnostic.Seen >= failAfter)
                            throw new IOException("Deliberate fixture-only capture failure");
                    }
                }
                if (status == 0x80010001) firstChanceExceptions++;
            }
        }
        catch { if (code is 2 or 3) threadCoverageFailures++; throw; }
        finally { Check(ContinueDebugEvent(eventPid, tid, status), "ContinueDebugEvent"); }
        if(live&&firstChanceExceptions>0)throw new IOException("Unexpected application exception; stop the diagnostic and verify target health.");
    }
}
catch (Exception error) { failure = error.ToString(); Console.Error.WriteLine(error.Message); }
finally
{
    // Suspend ALL tracked threads before restoring any. Then consume already queued
    // owned traps BEFORE detaching, while the artificial suspensions prevent new traps.
    if (attached && !exited)
    {
        var suspendedThreads = new List<nint>();
        foreach (var thread in threads.Values)
        {
            if (WaitForSingleObject(thread.Handle, 0) == 0) continue; // Already exited.
            if (SuspendThread(thread.Handle) != uint.MaxValue) suspendedThreads.Add(thread.Handle);
            else if (WaitForSingleObject(thread.Handle, 0) != 0) restoreFailures++;
        }
        foreach (var thread in threads.Values.Where(t => suspendedThreads.Contains(t.Handle)))
        {
            try
            {
                byte[] context = Context(thread.Handle); Put(context, 0, 0x10010);
                Put(context, 4, thread.Dr0); Put(context, 20, thread.Dr6); Put(context, 24, thread.Dr7);
                Check(Wow64SetThreadContext(thread.Handle, context), "Restore thread debug registers");
            }
            catch (Exception error) { restoreFailures++; Console.Error.WriteLine(error.Message); }
        }
        var pendingEvent = new byte[176];
        while (WaitForDebugEventEx(pendingEvent, 0))
        {
            shutdownEvents++;
            uint code = U32(pendingEvent, 0), eventPid = U32(pendingEvent, 4), tid = U32(pendingEvent, 8), status = 0x10002;
            if (code == 1)
            {
                uint exception = U32(pendingEvent, 16);
                if (exception is 0x80000004 or 0x4000001e && (ulong)Pointer(pendingEvent, 32) == handoff) shutdownOwnedTraps++;
                else if (exception is 0x80000003 or 0x4000001f && initialBreakpoint) initialBreakpoint = false;
                else status = 0x80010001;
            }
            if (code is 3 or 6) { nint file = Pointer(pendingEvent, 16); if (file != 0) CloseHandle(file); }
            if (!ContinueDebugEvent(eventPid, tid, status)) { restoreFailures++; break; }
        }
        if (!DebugActiveProcessStop(pid)) { restoreFailures++; failure ??= new Win32Exception(Marshal.GetLastWin32Error(), "Debugger detach failed").ToString(); }
        foreach (nint thread in suspendedThreads)
            if (WaitForSingleObject(thread, 0) != 0 && ResumeThread(thread) == uint.MaxValue) restoreFailures++;
    }
    foreach (var thread in threads.Values) CloseHandle(thread.Handle);
    elapsed.Stop();
    combatLog?.Dispose();
    if(live&&!exited)
    {
        try{var after=PlayerTestPreparation.Snapshot(pid);targetHealthy=!after.DebuggerPresent&&after.Name==liveSnapshot!.Name&&after.HeroId==liveSnapshot.HeroId&&after.Scene==5;File.WriteAllText(Path.Combine(output,"postflight.json"),JsonSerializer.Serialize(after,new JsonSerializerOptions{WriteIndented=true}));}
        catch(Exception error){failure??="Postflight health check failed: "+error.Message;}
    }
    if (diagnostic is not null)
    {
        diagnostic.Dispose();
        var summary = new { pid,stage,heroId=liveSnapshot?.HeroId,targetHealthy, started, ended = DateTimeOffset.UtcNow, elapsedSeconds = elapsed.Elapsed.TotalSeconds, attached, exited, cancelled, failure,combatLogError=combatLog?.Error?.ToString(),combatLog=combatLog?.Summary(),
            handoffFrames = diagnostic.Seen, totalObservedHandoffEvents = diagnostic.Seen + shutdownOwnedTraps, validFrames = diagnostic.Valid, savedFrames = diagnostic.Saved,
            droppedFrames = diagnostic.ReadFailures + diagnostic.InvalidFrames + diagnostic.QueueDrops + Math.Max(0, diagnostic.Valid - diagnostic.QueueDrops - diagnostic.Saved) + shutdownOwnedTraps,
            shutdownFramesNotCaptured = shutdownOwnedTraps,
            highAddressFrameCopies,readFailures = diagnostic.ReadFailures,readFailureReasons=diagnostic.ReadFailureReasons,readFailureExamples=diagnostic.ReadFailureExamples, invalidFrames = diagnostic.InvalidFrames, queueDrops = diagnostic.QueueDrops,
            writerUnpersisted = Math.Max(0, diagnostic.Valid - diagnostic.QueueDrops - diagnostic.Saved), writerError = diagnostic.WriterError?.ToString(),
            opcodeCounts = diagnostic.OpcodeCounts, headerCounts = diagnostic.HeaderCounts, returnAddressCounts = diagnostic.ReturnAddressCounts, exceptionCounts, debugEvents, shutdownEvents, shutdownOwnedTraps, firstChanceExceptions, threadCoverageFailures, restoreFailures,
            meanObserverWorkUs = diagnostic.Seen == 0 ? 0 : diagnostic.TotalPauseUs / diagnostic.Seen, maxObserverWorkUs = diagnostic.MaxPauseUs,
            upstreamDrops = "unknown: frames rejected before the handoff and server/network loss are not measured", attackerIdentity = "unproven" };
        string json = JsonSerializer.Serialize(summary, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(Path.Combine(output, "summary.json"), json); Console.WriteLine(json);
    }
    CloseHandle(game);
}
return failure is null && restoreFailures == 0 && diagnostic?.WriterError is null && combatLog?.Error is null &&(!live||targetHealthy) ? 0 : 1;
