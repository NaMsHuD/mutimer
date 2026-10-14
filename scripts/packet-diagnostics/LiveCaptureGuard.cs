using System.Text.Json;

namespace MuTimer.PacketDiagnostics;

internal static class LiveCaptureGuard
{
    public static PlayerSnapshot Validate(int pid,string preparation,string stage,int seconds,string? validatedCapture)
    {
        if(stage is not("revalidate" or "capture"))throw new ArgumentException("--stage revalidate or capture is required");
        if(seconds is <1 or >3600 || stage=="revalidate"&&seconds>10)throw new ArgumentException("Revalidation is limited to 10 seconds; capture is limited to one hour.");
        var prepared=JsonSerializer.Deserialize<PlayerSnapshot>(File.ReadAllText(Path.Combine(preparation,"preflight.json")))!;
        if(prepared.Pid!=pid)throw new InvalidDataException("Prepared PID differs; no attachment attempted.");
        var fresh=PlayerTestPreparation.Snapshot(pid);
        if(fresh.Name!=prepared.Name||fresh.HeroId!=prepared.HeroId||fresh.Scene!=5||fresh.DebuggerPresent)throw new InvalidDataException("Victim identity changed, world is unavailable, or another debugger is attached.");
        if(stage=="capture")
        {
            using var file=JsonDocument.Parse(File.ReadAllText(Path.Combine(validatedCapture??throw new ArgumentException("--validated-capture SHORT_CAPTURE_DIRECTORY is required"),"summary.json")));
            RequirePassedRevalidation(file.RootElement,pid,fresh.HeroId,DateTimeOffset.UtcNow);
        }
        return fresh;
    }
    public static void RequirePassedRevalidation(JsonElement summary,int pid,int heroId,DateTimeOffset now)
    {
        if(summary.GetProperty("stage").GetString()!="revalidate"||summary.GetProperty("pid").GetInt32()!=pid||summary.GetProperty("heroId").GetInt32()!=heroId||!summary.GetProperty("targetHealthy").GetBoolean()||!summary.GetProperty("attached").GetBoolean()||summary.GetProperty("failure").ValueKind!=JsonValueKind.Null||summary.GetProperty("exited").GetBoolean()||summary.GetProperty("cancelled").GetBoolean()||summary.GetProperty("validFrames").GetInt64()<1||summary.GetProperty("restoreFailures").GetInt32()!=0||summary.GetProperty("firstChanceExceptions").GetInt64()!=0||summary.GetProperty("readFailures").GetInt64()!=0||summary.GetProperty("invalidFrames").GetInt64()!=0||summary.GetProperty("queueDrops").GetInt64()!=0||summary.GetProperty("writerUnpersisted").GetInt64()!=0||summary.GetProperty("writerError").ValueKind!=JsonValueKind.Null||summary.GetProperty("combatLogError").ValueKind!=JsonValueKind.Null)throw new InvalidDataException("Short revalidation did not pass; long capture refused.");
        var age=now-summary.GetProperty("ended").GetDateTimeOffset();
        if(age<TimeSpan.Zero||age>TimeSpan.FromMinutes(20))throw new InvalidDataException("Revalidation is stale; repeat the short check.");
    }
}
