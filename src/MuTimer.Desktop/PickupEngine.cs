using System;
using System.Collections.Generic;
using System.Linq;

namespace MuTimer;

// Reports accepted input and observed requests, never invented collected items.
public sealed class PickupEngine
{
    public static PickupPlan Plan(PickupOptions options,WorldPoint? hero,IReadOnlyList<GroundDrop> drops,bool foreground,bool stationary,bool chatFocused,bool busy,bool keyHeld)
    {
        var candidates=drops.OrderBy(d=>d.Slot).Select(d=>{
            double? distance=hero?.Distance(d.Position)/100;
            string? filter=ValuableItems.Match(d.Name,d.Level);
            string reason=!d.Visible?"not-visible":distance is null?"hero-unreadable":!double.IsFinite(distance.Value)?"invalid-distance":distance>=3?"outside-native-range":distance>=Math.Clamp(options.Radius,.5,3)?"outside-radius":options.UseFilters&&d.Name is null?"name-unavailable":options.UseFilters&&(filter is null||!options.Filters.Contains(filter))?"filter-rejected":"eligible";
            return new PickupCandidate(d,distance,reason,reason=="eligible");
        }).ToArray();
        // Space scans by slot. Showing every candidate explains why a matching
        // later item cannot be safely selected through this ordinary hotkey.
        var first=candidates.FirstOrDefault(c=>c.Drop.Visible&&c.Distance is >=0 and <3);
        string status=!options.Armed?"off":!foreground?"background":hero is null?"hero-unreadable":!stationary?"moving":chatFocused||keyHeld?"user-input":busy?"waiting-server":first is null?"no-drop":first.Reason=="outside-radius"?"outside-radius":!first.Eligible?"blocked-item":"ready";
        return new(new(status,first?.Drop),candidates);
    }
    private readonly Queue<object> log = new();
    private string? status;
    private sealed record Identity(int Slot,int Type,int Level,WorldPoint Position);
    private static Identity Key(GroundDrop d)=>new(d.Slot,d.Type,d.Level,d.Position);
    private GroundDrop? stableTarget;private int stableSamples;
    public PickupDecision Qualify(PickupPlan plan,bool modal)
    {
        var decision=plan.Decision;
        if(decision.Drop is null||stableTarget is null||Key(decision.Drop)!=Key(stableTarget)){stableTarget=decision.Drop;stableSamples=decision.Drop is null?0:1;}else if(stableTarget is not null)stableSamples++;
        if(decision.Status!="ready")return decision;
        if(modal)return new("client-modal",decision.Drop);
        if(stableSamples<2)return new("target-settling",decision.Drop);
        if(pending is not null)return new("awaiting-result",decision.Drop);
        if(decision.Drop is not null&&!CanAttempt(decision.Drop))return new("retry-exhausted",decision.Drop);
        return decision;
    }
    private readonly Dictionary<Identity,int> retries=new();
    private GroundDrop? pending;
    private long pendingUntil;
    private object? outcome;
    public long Failed { get; private set; }
    public long Disappeared { get; private set; }
    public long Attempts { get; private set; }
    public long Requests { get; private set; }
    public long Keys { get; private set; }
    public long NextAttempt { get; private set; }
    public void InvalidateTarget(){stableTarget=null;stableSamples=0;}
    public void Reset(bool clearStatistics=true){if(clearStatistics){Attempts=Requests=Keys=Failed=Disappeared=0;log.Clear();}NextAttempt=0;retries.Clear();pending=null;outcome=null;status=null;stableTarget=null;stableSamples=0;}
    public bool CanAttempt(GroundDrop drop)=>!retries.TryGetValue(Key(drop),out int count)||count<3;
    public bool AwaitingResult(GroundDrop drop)=>pending is not null&&Key(pending)==Key(drop);
    public void InputFailure(string message,long time){Failed++;outcome=new{status="input-failed",message};Add(new{at=time,status="input-failed",message});}
    public void Observe(IReadOnlyList<GroundDrop> drops,long tick)
    {
        // Disappearance can be caused by another player, expiry or the built-in
        // collector. It is not evidence of inventory acquisition by MuTimer.
        if(pending is not null){
            if(!drops.Any(d=>Key(d)==Key(pending))){Disappeared++;outcome=new{status="disappeared-unverified",item=pending.Name};pending=null;}
            else if(tick>=pendingUntil){Failed++;outcome=new{status="request-timeout-item-still-present",item=pending.Name};pending=null;}
        }
        foreach(var key in retries.Keys.Where(k=>!drops.Any(d=>Key(d)==k)).ToArray())retries.Remove(key);
    }
    public void Transition(string value,long time){if(value==status)return;status=value;Add(new{at=time,status=value});}
    public void Attempt(PickupPulse pulse,long tick,long time,PickupOptions options,string? item,GroundDrop? drop=null)
    {
        if(!pulse.Sent)return;
        Attempts++;if(pulse.KeyObserved)Keys++;if(pulse.RequestObserved)Requests++;
        if(drop is not null)retries[Key(drop)]=retries.GetValueOrDefault(Key(drop))+1;
        if(pulse.RequestObserved&&drop is not null){pending=drop;pendingUntil=tick+Math.Max(3000,options.RetryMs);}
        else if(!pulse.RequestObserved){Failed++;outcome=new{status=pulse.KeyObserved?"no-request-observed":"key-not-seen",item};}
        NextAttempt=tick+(pulse.RequestObserved?options.IntervalMs:Math.Max(options.IntervalMs,options.RetryMs));
        Add(new{at=time,status=pulse.RequestObserved?"request-observed":"unconfirmed-input",item,windows_accepted=pulse.Sent,key_observed=pulse.KeyObserved,request_observed=pulse.RequestObserved});
    }
    private void Add(object value){log.Enqueue(value);while(log.Count>60)log.Dequeue();}
    public object Wire(long tick)=>new{engine="stable-target-state-machine-v1",target_stable_samples=stableSamples,attempts=Attempts,key_transitions=Keys,requests_observed=Requests,unconfirmed=Attempts-Requests,confirmed_pickups=(long?)null,failed_attempts=Failed,disappeared_unverified=Disappeared,last_result=outcome,retry_limit=3,exhausted_targets=retries.Count(p=>p.Value>=3),next_attempt_ms=Math.Max(0,NextAttempt-tick),inventory_confirmation_available=false,log=log.ToArray()};
}
