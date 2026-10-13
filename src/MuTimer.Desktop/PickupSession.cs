using System;
using System.Collections.Generic;

namespace MuTimer;

// Reports accepted input and observed requests, never invented collected items.
public sealed class PickupSession
{
    private readonly Queue<object> log = new();
    private string? status;
    public long Attempts { get; private set; }
    public long Requests { get; private set; }
    public long Keys { get; private set; }
    public long NextAttempt { get; private set; }
    public void Reset(){Attempts=Requests=Keys=NextAttempt=0;log.Clear();status=null;}
    public void Transition(string value,long time){if(value==status)return;status=value;Add(new{at=time,status=value});}
    public void Attempt(PickupPulse pulse,long tick,long time,PickupOptions options,string? item)
    {
        if(!pulse.Sent)return;
        Attempts++;if(pulse.KeyObserved)Keys++;if(pulse.RequestObserved)Requests++;
        NextAttempt=tick+(pulse.RequestObserved?options.IntervalMs:Math.Max(options.IntervalMs,options.RetryMs));
        Add(new{at=time,status=pulse.RequestObserved?"request-observed":"unconfirmed-input",item,windows_accepted=pulse.Sent,key_observed=pulse.KeyObserved,request_observed=pulse.RequestObserved});
    }
    private void Add(object value){log.Enqueue(value);while(log.Count>60)log.Dequeue();}
    public object Wire(long tick)=>new{attempts=Attempts,key_transitions=Keys,requests_observed=Requests,unconfirmed=Attempts-Requests,next_attempt_ms=Math.Max(0,NextAttempt-tick),inventory_confirmation_available=false,log=log.ToArray()};
}
