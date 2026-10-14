using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;

namespace MuTimer.PacketDiagnostics;

// Polling stays VM_READ/QUERY only. This recorder never issues game input or debugger calls.
internal sealed class SessionRecorder : IDisposable
{
    readonly BlockingCollection<(string Stream,string Line)> queue=new(4096);
    readonly CancellationTokenSource cancellation=new();
    readonly Task observer,writer;
    readonly ConcurrentDictionary<string,long> counts=new();
    long sequence,saved,drops;
    public volatile Exception? Error;
    public SessionRecorder(int pid,string directory)
    {
        writer=Task.Run(()=>{
            try
            {
                using var combat=new StreamWriter(new FileStream(Path.Combine(directory,"combat.jsonl"),FileMode.CreateNew,FileAccess.Write,FileShare.Read));
                using var observations=new StreamWriter(new FileStream(Path.Combine(directory,"observations.jsonl"),FileMode.CreateNew,FileAccess.Write,FileShare.Read));
                var flush=Stopwatch.StartNew();
                while(!queue.IsCompleted)
                {
                    if(queue.TryTake(out var entry,250)){(entry.Stream=="combat"?combat:observations).WriteLine(entry.Line);Interlocked.Increment(ref saved);}
                    if(flush.Elapsed.TotalSeconds>=1){combat.Flush();observations.Flush();flush.Restart();}
                }
            }
            catch(Exception error){Error=error;cancellation.Cancel();}
        });
        observer=Task.Run(async()=>{
            try
            {
                using var client=new MuTimer.BlessProcessClient(Publish,diagnosticPublish:Publish,rememberInstallation:false);
                await client.RunAsync(pid,cancellation.Token);
            }
            catch(OperationCanceledException)when(cancellation.IsCancellationRequested){}
            catch(Exception error){Error=error;}
        });
    }
    void Publish(object payload)
    {
        var body=JsonSerializer.SerializeToElement(payload);
        string type=body.GetProperty("type").GetString()!;
        counts.AddOrUpdate(type,1,(_,value)=>value+1);
        long seq=Interlocked.Increment(ref sequence);
        string line=JsonSerializer.Serialize(new{sequence=seq,utc=DateTimeOffset.UtcNow,monotonicTick=Stopwatch.GetTimestamp(),source="read-only-memory-observer",body});
        bool combat=type is "combatSample" or "worldContext" or "combatSnapshot" or "targetDamage" or "playerDeathUnclassified" or "clientEvents";
        if(!queue.TryAdd((combat?"combat":"observations",line)))Interlocked.Increment(ref drops);
    }
    public object Summary()=>new{observations=Interlocked.Read(ref sequence),saved=Interlocked.Read(ref saved),queueDrops=Interlocked.Read(ref drops),writerUnpersisted=Math.Max(0,sequence-drops-saved),types=counts.OrderBy(x=>x.Key).ToDictionary(x=>x.Key,x=>x.Value),error=Error?.ToString(),attackerIdentity="unproven",pollingLimit="100ms requested cadence, not complete event coverage; changing/unreadable values are omitted"};
    public void Dispose(){cancellation.Cancel();observer.GetAwaiter().GetResult();queue.CompleteAdding();writer.GetAwaiter().GetResult();cancellation.Dispose();queue.Dispose();}
}
