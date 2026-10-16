using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace MuTimer;

public sealed record DeathPresentation(string Title,string Message);
public static class DeathLogFormatter
{
    public static DeathPresentation Format(JsonElement record)
    {
        JsonElement Field(string key)=>record.TryGetProperty(key,out var value)?value:default;
        string Text(string key)=>Field(key).ValueKind is JsonValueKind.Null or JsonValueKind.Undefined?"Unknown":Field(key).ToString();
        double? Number(string key)=>Field(key).ValueKind==JsonValueKind.Number&&Field(key).TryGetDouble(out double n)&&double.IsFinite(n)&&n>=0?n:null;
        string N(double? number)=>number?.ToString("N0",CultureInfo.InvariantCulture)??"Unknown";
        bool Known(string key)=>Field(key).ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined);
        bool kill=Text("event_kind")=="kill",confirmed=Field("confirmed_pvp").ValueKind==JsonValueKind.True;
        string title=(kill?"Kill recorded · "+Text("victim"):(confirmed?"PvP death":"Observed death")+" · "+Text("killer"));
        var lines=new List<string>();long at=Field("at").ValueKind==JsonValueKind.Number&&Field("at").TryGetInt64(out long timestamp)?timestamp:0;
        if(at is >=0 and <=253402300799999)
        {
            TimeZoneInfo zone;try{zone=TimeZoneInfo.FindSystemTimeZoneById("Europe/Riga");}catch(TimeZoneNotFoundException){zone=TimeZoneInfo.FindSystemTimeZoneById("FLE Standard Time");}
            lines.Add(TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeMilliseconds(at),zone).ToString("yyyy-MM-dd HH:mm:ss.fff zzz",CultureInfo.InvariantCulture));
        }
        lines.Add(kill?"Victim: "+Text("victim"):"Killer: "+Text("killer"));
        if(new[]{"hp","max_hp","sd","max_sd"}.Any(Known))lines.Add($"{(kill?"Victim":"Your")} observed resources: HP {N(Number("hp"))} / {N(Number("max_hp"))} · SD {N(Number("sd"))} / {N(Number("max_sd"))}");
        var server=Field("server_damage_samples");
        var hits=server.ValueKind==JsonValueKind.Array?server.EnumerateArray().Where(s=>s.ValueKind==JsonValueKind.Object&&Valid(s,"hp_damage")&&Valid(s,"sd_damage")&&Valid(s,"at")).OrderBy(s=>s.GetProperty("at").GetDouble()).TakeLast(200).ToArray():Array.Empty<JsonElement>();
        if(hits.Length>0)
        {
            double hp=hits.Sum(s=>s.GetProperty("hp_damage").GetDouble()),sd=hits.Sum(s=>s.GetProperty("sd_damage").GetDouble());
            bool partial=Field("server_window_observed").ValueKind!=JsonValueKind.True||Field("server_damage_truncated").ValueKind==JsonValueKind.True;
            lines.Add($"Server received (up to last 5s{(partial?", partial window":"")}): HP {N(hp)} · SD {N(sd)} · {hits.Length} {(hits.Length==1?"packet":"packets")}");
            var last=hits[^1];string Kind(JsonElement sample)=>sample.TryGetProperty("kind",out var kind)&&kind.ValueKind==JsonValueKind.String?kind.GetString()!:"unclassified";
            lines.Add($"Last server hit: HP {N(last.GetProperty("hp_damage").GetDouble())} · SD {N(last.GetProperty("sd_damage").GetDouble())} · {Kind(last)} ({Math.Max(0,at-last.GetProperty("at").GetDouble()):0} ms before event)");
            lines.Add("Server hit packets (victim verified; individual attackers unavailable):");
            foreach(var sample in hits.TakeLast(10))lines.Add($"  -{Math.Max(0,at-sample.GetProperty("at").GetDouble()):0} ms · HP {N(sample.GetProperty("hp_damage").GetDouble())} · SD {N(sample.GetProperty("sd_damage").GetDouble())} · {Kind(sample)}");
            if(hits.Length>10)lines.Add($"  Showing latest 10 of {hits.Length}; totals include all retained packets.");
        }
        else lines.Add("Server damage: no matching hit packets captured before this event.");
        var observed=Field("damage_samples");
        var observations=observed.ValueKind==JsonValueKind.Array?observed.EnumerateArray().Where(s=>s.ValueKind==JsonValueKind.Object&&Valid(s,"amount")).TakeLast(60).ToArray():Array.Empty<JsonElement>();
        if(observations.Length>0)
        {
            string Kind(JsonElement sample)=>sample.TryGetProperty("kind",out var kind)?kind.ToString():"observation";
            double hp=observations.Where(s=>Kind(s)=="HP loss").Sum(s=>s.GetProperty("amount").GetDouble()),sd=observations.Where(s=>Kind(s)=="SD loss").Sum(s=>s.GetProperty("amount").GetDouble());
            lines.Add($"Observed resource decreases: HP {N(hp)} · SD {N(sd)}");
            lines.Add("Client observations (separate from server totals):");
            foreach(var sample in observations.TakeLast(10))lines.Add($"  {Kind(sample)} · {N(sample.GetProperty("amount").GetDouble())}");
            if(observations.Length>10)lines.Add($"  Showing latest 10 of {observations.Length} observations.");
        }
        else lines.Add("Client observations: none captured for this event.");
        if(Number("skill_id") is double skill)lines.Add("Death skill ID: "+skill.ToString("0",CultureInfo.InvariantCulture));else if(Known("skill"))lines.Add("Skill: "+Text("skill"));
        if(Number("attack_speed") is double speed)lines.Add("Attacker attack-speed stat: "+N(speed)+" (verified)");
        if(Number("attacker_skill_messages") is double count&&count>=3&&Number("attacker_skill_span_ms") is double span&&span>=1000)
            lines.Add($"Killer skill-animation messages: {count:0} over {span/1000:0.00}s · {(count-1)*1000/span:0.00} messages/s (not the attack-speed stat)");
        var unavailable=new List<string>();
        if(Number("class_id") is double cls&&cls<=6&&Math.Truncate(cls)==cls)
        {
            string evidence=Text("class_evidence");
            string suffix=evidence.StartsWith("Decoded C2/12",StringComparison.Ordinal)?" (decoded player packet)":Known("class_evidence")?" (client observed)":"";
            lines.Add("Attacker class family: "+new[]{"Dark Wizard","Dark Knight","Fairy Elf","Magic Gladiator","Dark Lord","Summoner","Rage Fighter"}[(int)cls]+suffix);
        }
        else unavailable.Add("class");
        if(Number("level") is double level)lines.Add("Attacker level: "+N(level));else unavailable.Add("level");
        if(Number("defense") is double defense)lines.Add("Attacker defense: "+N(defense));else unavailable.Add("defense");
        if(!Known("attack_speed"))unavailable.Add("attack-speed stat");
        if(unavailable.Count>0)lines.Add("Attacker "+string.Join(", ",unavailable)+": unavailable from validated received data.");
        if(Number("distance") is double distance)lines.Add("Last client-observed distance: "+distance.ToString("0.0",CultureInfo.InvariantCulture)+" tiles");
        lines.Add("Location: "+Text("map")+(Known("x")&&Known("y")?" · "+Text("x")+", "+Text("y"):""));
        lines.Add("Evidence: "+Text("source"));lines.Add("Time: "+Text("timestamp_precision"));
        return new(title,string.Join("\n",lines));
    }
    static bool Valid(JsonElement value,string key)=>value.TryGetProperty(key,out var field)&&field.ValueKind==JsonValueKind.Number&&field.TryGetDouble(out double number)&&double.IsFinite(number)&&number>=0;
}
