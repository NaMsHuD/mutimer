using System;
using System.Collections.Generic;
using System.Linq;

namespace MuTimer;

public sealed record DeathDamageSample(long At, string Direction, string Kind, uint Amount, string Evidence, string? Attacker = null);

// Resource changes prove loss, not who caused it. Floating numbers can be visual
// effects and have no attacker ID, so neither signal confirms a PvP killing blow.
public sealed class DeathCombatTracker
{
    private string? session;
    private long lastTick;
    private uint? hp, sd;
    private readonly List<DeathDamageSample> samples = new();
    private Dictionary<int, DamagePoint> previousPoints = new();

    public void Observe(string? identity, ObservedStats? stats, IReadOnlyList<DamagePoint> points, float heroX, float heroY, long tick, long at, IReadOnlyList<AttackerCandidate>? attackers = null)
    {
        // Players targeting the hero at this poll are a lead, not proof: the target field may be stale.
        string? lead = NearbyPlayerParser.Describe(attackers);
        bool prime=identity is null || identity!=session || tick<=lastTick || tick-lastTick>1500;
        if(prime)
        {
            session=identity;hp=null;sd=null;samples.Clear();previousPoints.Clear();
        }
        if(identity is null)return;
        samples.RemoveAll(item=>at-item.At>10000);
        if(stats?.Hp is uint currentHp && hp is uint oldHp && oldHp>currentHp)
            samples.Add(new(at,"taken","HP loss",oldHp-currentHp,"Observed health change",lead));
        if(stats?.Sd is uint currentSd && sd is uint oldSd && oldSd>currentSd)
            samples.Add(new(at,"taken","SD loss",oldSd-currentSd,"Observed shield change",lead));
        hp=stats?.Hp;sd=stats?.Sd;
        if(!prime&&float.IsFinite(heroX)&&float.IsFinite(heroY))foreach(var point in points)
        {
            if(previousPoints.TryGetValue(point.Slot,out var old)&&point.Gravity<=old.Gravity+.5f)continue;
            if(Math.Abs(point.X-heroX)>3||Math.Abs(point.Y-heroY)>3)continue;
            string? kind=CombatParser.Close(point.R,1)&&CombatParser.Close(point.G,0)&&CombatParser.Close(point.B,0)?"HP number":
                CombatParser.Close(point.R,.8f)&&CombatParser.Close(point.G,1)&&CombatParser.Close(point.B,0)?"SD number":null;
            if(kind is not null)samples.Add(new(at,"taken",kind,point.Value,"Nearby floating number; attacker unknown",lead));
        }
        previousPoints=points.ToDictionary(point=>point.Slot);lastTick=tick;
        if(samples.Count>60)samples.RemoveRange(0,samples.Count-60);
    }

    public DeathDamageSample[] Recent(long at)=>samples.Where(item=>at-item.At is >=0 and <=5000).ToArray();
}
