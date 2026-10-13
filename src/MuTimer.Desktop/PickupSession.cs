using System;
using System.Collections.Generic;
using System.Linq;

namespace MuTimer;

// Reports accepted input and observed requests, never invented collected items.
public sealed class PickupSession
{
    private readonly Queue<object> log = new();
    private string? status;
    private readonly Dictionary<GroundDrop,int> retries=new();
    private GroundDrop? pending;
    private long pendingUntil;
    private object? outcome;
    public long Failed { get; private set; }
    public long Disappeared { get; private set; }
    public long Attempts { get; private set; }
    public long Requests { get; private set; }
    public long Keys { get; private set; }
    public long NextAttempt { get; private set; }
    public void Reset(){Attempts=Requests=Keys=NextAttempt=Failed=Disappeared=0;log.Clear();retries.Clear();pending=null;outcome=null;status=null;}
    public bool CanAttempt(GroundDrop drop)=>!retries.TryGetValue(drop,out int count)||count<3;
    public bool AwaitingResult(GroundDrop drop)=>pending==drop;
    public void InputFailure(string message,long time){Failed++;outcome=new{status="input-failed",message};Add(new{at=time,status="input-failed",message});}
    public void Observe(IReadOnlyList<GroundDrop> drops,long tick)
    {
        // Disappearance can be caused by another player, expiry or the built-in
        // collector. It is not evidence of inventory acquisition by MuTimer.
        if(pending is not null){
            if(!drops.Contains(pending)){Disappeared++;outcome=new{status="disappeared-unverified",item=pending.Name};pending=null;}
            else if(tick>=pendingUntil){Failed++;outcome=new{status="request-timeout-item-still-present",item=pending.Name};pending=null;}
        }
        foreach(var key in retries.Keys.Where(k=>!drops.Contains(k)).ToArray())retries.Remove(key);
    }
    public void Transition(string value,long time){if(value==status)return;status=value;Add(new{at=time,status=value});}
    public void Attempt(PickupPulse pulse,long tick,long time,PickupOptions options,string? item,GroundDrop? drop=null)
    {
        if(!pulse.Sent)return;
        Attempts++;if(pulse.KeyObserved)Keys++;if(pulse.RequestObserved)Requests++;
        if(drop is not null)retries[drop]=retries.GetValueOrDefault(drop)+1;
        if(pulse.RequestObserved&&drop is not null){pending=drop;pendingUntil=tick+Math.Max(3000,options.RetryMs);}
        else if(!pulse.RequestObserved){Failed++;outcome=new{status=pulse.KeyObserved?"no-request-observed":"key-not-seen",item};}
        NextAttempt=tick+(pulse.RequestObserved?options.IntervalMs:Math.Max(options.IntervalMs,options.RetryMs));
        Add(new{at=time,status=pulse.RequestObserved?"request-observed":"unconfirmed-input",item,windows_accepted=pulse.Sent,key_observed=pulse.KeyObserved,request_observed=pulse.RequestObserved});
    }
    private void Add(object value){log.Enqueue(value);while(log.Count>60)log.Dequeue();}
    public object Wire(long tick)=>new{attempts=Attempts,key_transitions=Keys,requests_observed=Requests,unconfirmed=Attempts-Requests,confirmed_pickups=(long?)null,failed_attempts=Failed,disappeared_unverified=Disappeared,last_result=outcome,retry_limit=3,exhausted_targets=retries.Count(p=>p.Value>=3),next_attempt_ms=Math.Max(0,NextAttempt-tick),inventory_confirmation_available=false,log=log.ToArray()};
}
