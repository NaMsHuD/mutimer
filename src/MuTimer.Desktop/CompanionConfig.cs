using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MuTimer;

public static class CompanionConfig
{
    private static readonly JsonElement Empty=JsonSerializer.SerializeToElement(new{});
    public static JsonElement Group(JsonElement state,string name)=>state.TryGetProperty("companion",out var root)&&root.ValueKind==JsonValueKind.Object&&root.TryGetProperty(name,out var group)&&group.ValueKind==JsonValueKind.Object?group:Empty;
    public static bool Flag(JsonElement group,string key,bool fallback=false)=>group.TryGetProperty(key,out var value)&&value.ValueKind is JsonValueKind.True or JsonValueKind.False?value.GetBoolean():fallback;
    public static double Number(JsonElement group,string key,double fallback,double low,double high)=>group.TryGetProperty(key,out var value)&&value.ValueKind==JsonValueKind.Number&&value.TryGetDouble(out double n)&&double.IsFinite(n)?Math.Clamp(n,low,high):fallback;
    public static string Text(JsonElement group,string key,string fallback="",int maximum=300)=>group.TryGetProperty(key,out var value)&&value.ValueKind==JsonValueKind.String&&value.GetString() is string text&&text.Length<=maximum&&!text.Contains('\0')?text:fallback;
    public static string Color(JsonElement group,string key,string fallback)=>Regex.IsMatch(Text(group,key),"^#[a-fA-F0-9]{6}$")?Text(group,key):fallback;
    public static double? Position(JsonElement group,string key)=>group.TryGetProperty(key,out var value)&&value.ValueKind==JsonValueKind.Number&&value.TryGetDouble(out double n)&&double.IsFinite(n)&&Math.Abs(n)<=100000?n:null;
    public static int[] Warnings(JsonElement state,string kind)
    {
        var n=Group(state,"notifications");string key=kind=="event"?"eventWarnings":"bossWarnings";
        if(n.TryGetProperty(key,out var values)&&values.ValueKind==JsonValueKind.Array)return values.EnumerateArray().Select(v=>v.GetInt32()).Distinct().OrderDescending().ToArray();
        var settings=state.GetProperty(kind=="event"?"eventSettings":"settings");return new[]{settings.GetProperty("leadSeconds").GetInt32()};
    }
    public static void Validate(JsonElement state)
    {
        if(!state.TryGetProperty("companion",out var root))return;
        if(root.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("Invalid companion preferences.");
        foreach(string key in new[]{"appearance","character","notifications","names","dps","deaths"})if(root.TryGetProperty(key,out var group)&&group.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("Invalid companion preference group.");
        var c=Group(state,"character");string id=Text(c,"modelId");
        if(c.TryGetProperty("modelId",out _)&&id!=""&&!Regex.IsMatch(id,"^[a-f0-9]{64}\\.obj$"))throw new InvalidDataException("Invalid character model identity.");
        string assetId=Text(c,"assetId");if(c.TryGetProperty("assetId",out _)&&assetId!=""&&!Regex.IsMatch(assetId,"^[a-f0-9]{64}\\.zip$"))throw new InvalidDataException("Invalid character asset identity.");
        var d=Group(state,"dps");if(d.TryGetProperty("limit",out var limit)&&(!limit.TryGetInt32(out int l)||l is not (0 or 5 or 10 or 15 or 20)))throw new InvalidDataException("Invalid nearby player limit.");if(d.TryGetProperty("sort",out var sort)&&sort.GetString() is not ("distance" or "dps"))throw new InvalidDataException("Invalid nearby player order.");
        var death=Group(state,"deaths");foreach(string toggle in new[]{"enabled","packetCapture","autoPopup","sound"})if(death.TryGetProperty(toggle,out var flag)&&flag.ValueKind is not (JsonValueKind.True or JsonValueKind.False))throw new InvalidDataException("Invalid death preference.");
        if(death.TryGetProperty("records",out var records)&&(records.ValueKind!=JsonValueKind.Array||records.GetArrayLength()>5||records.EnumerateArray().Any(r=>r.ValueKind!=JsonValueKind.Object||!r.TryGetProperty("id",out var id)||id.ValueKind!=JsonValueKind.String||id.GetString()!.Length>160||!r.TryGetProperty("at",out var at)||!at.TryGetInt64(out long time)||time<0||time>253402300799999||!r.TryGetProperty("confirmed_pvp",out var confirmed)||confirmed.ValueKind is not (JsonValueKind.True or JsonValueKind.False)||!r.TryGetProperty("source",out var source)||source.ValueKind!=JsonValueKind.String||source.GetString()!.Length>160)))throw new InvalidDataException("Invalid death history.");
        var n=Group(state,"notifications");
        if(death.TryGetProperty("records",out var deathRecords)&&deathRecords.ValueKind==JsonValueKind.Array)
            foreach(var record in deathRecords.EnumerateArray())if(record.TryGetProperty("server_damage_samples",out var samples)&&(samples.ValueKind!=JsonValueKind.Array||samples.GetArrayLength()>200))throw new InvalidDataException("Invalid server damage history.");
        foreach(string key in new[]{"bossWarnings","eventWarnings"})if(n.TryGetProperty(key,out var values))
        {
            if(values.ValueKind!=JsonValueKind.Array||values.GetArrayLength() is <1 or >6||values.EnumerateArray().Any(v=>v.ValueKind!=JsonValueKind.Number||!v.TryGetInt32(out int lead)||lead is <0 or >86400)||values.EnumerateArray().Select(v=>v.GetInt32()).Distinct().Count()!=values.GetArrayLength())throw new InvalidDataException("Invalid reminder warning times.");
        }
        foreach(string key in new[]{"quietStart","quietEnd"})if(n.TryGetProperty(key,out var time)&&(time.ValueKind!=JsonValueKind.String||!Regex.IsMatch(time.GetString()??"","^(?:[01]\\d|2[0-3]):[0-5]\\d$")))throw new InvalidDataException("Invalid quiet hours.");
    }
    public static bool Quiet(JsonElement state,DateTimeOffset now)
    {
        var n=Group(state,"notifications");if(!Flag(n,"quietEnabled"))return false;
        TimeZoneInfo zone;try{zone=TimeZoneInfo.FindSystemTimeZoneById("Europe/Riga");}catch(TimeZoneNotFoundException){zone=TimeZoneInfo.FindSystemTimeZoneById("FLE Standard Time");}
        var local=TimeZoneInfo.ConvertTime(now,zone);int minute=local.Hour*60+local.Minute;
        int Minute(string value)=>int.Parse(value[..2],CultureInfo.InvariantCulture)*60+int.Parse(value[3..],CultureInfo.InvariantCulture);
        int a=Minute(Text(n,"quietStart","23:00")),b=Minute(Text(n,"quietEnd","07:00"));
        return a==b||(a<b?minute>=a&&minute<b:minute>=a||minute<b);
    }
}

public sealed record ReminderNotice(string Key,string Title,string Body,string Kind,string? EventId=null);
public static class ReminderPlanner
{
    public static IEnumerable<(string Key,int Lead)> Stages(string identity,long at,long now,int[] warnings,JsonElement settings,HashSet<string> delivered)
    {
        var ordered=warnings.OrderDescending().ToArray();
        for(int i=0;i<ordered.Length;i++)
        {
            long start=at-ordered[i]*1000L,until=i+1<ordered.Length?at-ordered[i+1]*1000L:at+30000;
            if(now<start||now>=until)continue;
            long elapsed=now-start;bool repeat=CompanionConfig.Flag(settings,"repeat");
            int interval=(int)CompanionConfig.Number(settings,"repeatSeconds",120,30,1800);
            int index=repeat?(int)(elapsed/(interval*1000L)):0;
            if((!repeat&&elapsed>60000)||index>=(int)CompanionConfig.Number(settings,"repeatLimit",2,1,5))continue;
            string key=$"{identity}|at={at}|lead={ordered[i]}|repeat={index}";
            if(!delivered.Contains(key))yield return(key,ordered[i]);
        }
    }
    private static string Remaining(long at,long now){long seconds=Math.Max(0,(at-now+999)/1000);return $"{seconds/60:00}:{seconds%60:00}";}
    private static string Format(string text,Dictionary<string,string> values){foreach(var p in values)text=text.Replace("{"+p.Key+"}",p.Value,StringComparison.Ordinal);return text.Length>500?text[..500]:text;}
    public static List<ReminderNotice> Bosses(JsonElement state,long now,HashSet<string> delivered)
    {
        var result=new List<ReminderNotice>();var n=CompanionConfig.Group(state,"notifications");
        var disabled=n.TryGetProperty("bossDisabled",out var d)&&d.ValueKind==JsonValueKind.Array?d.EnumerateArray().Select(v=>v.GetString()).ToHashSet():new HashSet<string?>();
        foreach(var timer in state.GetProperty("timers").EnumerateArray())
        {
            if(timer.GetProperty("alertAt").ValueKind!=JsonValueKind.Number||disabled.Contains(timer.GetProperty("id").GetString()))continue;
            string id=timer.GetProperty("eventId").GetString()!;if(delivered.Contains(id))continue;
            long at=timer.GetProperty("alertAt").GetInt64();
            foreach(var stage in Stages("boss|"+id,at,now,CompanionConfig.Warnings(state,"mob"),n,delivered))
            {
                string server=timer.TryGetProperty("server",out var s)?s.GetString() switch{"main"=>"Main","sub1"=>"Sub12","sub2"=>"Sub13",_=>"Unassigned"}:"Unassigned";
                var text=Format(CompanionConfig.Text(n,"bossMessage","{boss} · {map} {server} · expected in {remaining}"),new(){["boss"]=timer.GetProperty("name").GetString()!,["map"]=timer.GetProperty("map").GetString()!,["server"]=server,["remaining"]=Remaining(at,now)});
                result.Add(new(stage.Key,"Boss respawn estimate",text+" · spawn unconfirmed","mob"));
            }
        }
        return result;
    }
    public static List<ReminderNotice> Events(JsonElement state,DateTimeOffset now,EventSchedule schedule,HashSet<string> delivered)
    {
        var result=new List<ReminderNotice>();var n=CompanionConfig.Group(state,"notifications");
        foreach(var slot in schedule.Scheduled(state,now))
        {
            if(delivered.Contains(slot.Key))continue;
            foreach(var stage in Stages("event|"+slot.Key,slot.At.ToUnixTimeMilliseconds(),now.ToUnixTimeMilliseconds(),CompanionConfig.Warnings(state,"event"),n,delivered))
            {
                string template=CompanionConfig.Text(n,"eventMessage","{event} · {phase} in {remaining} {map}");
                if(n.TryGetProperty("eventMessages",out var map)&&map.TryGetProperty(slot.EventId,out var custom)&&custom.ValueKind==JsonValueKind.String&&!string.IsNullOrWhiteSpace(custom.GetString()))template=custom.GetString()!;
                string text=Format(template,new(){["event"]=slot.Name,["phase"]=slot.Marker.ToLowerInvariant(),["remaining"]=Remaining(slot.At.ToUnixTimeMilliseconds(),now.ToUnixTimeMilliseconds()),["map"]=slot.Map??""});
                result.Add(new(stage.Key,"Event reminder",text,"event",slot.EventId));
            }
        }
        return result;
    }
    public static void Prune(HashSet<string> delivered,long now)
    {
        // Timestamped keys expire after their last possible emission window.
        // Legacy keys are retained for compatibility with existing delivery history.
        delivered.RemoveWhere(key=>Regex.Match(key,@"\|at=(\d+)\|") is var match&&match.Success&&long.TryParse(match.Groups[1].Value,out long at)&&at<now-60000);
    }
}

public sealed record PixelRect(double X,double Y,double Width,double Height);
public static class CompanionLayout
{
    public static PixelRect Clamp(PixelRect value,PixelRect work)=>new(Math.Clamp(value.X,work.X,work.X+Math.Max(0,work.Width-value.Width)),Math.Clamp(value.Y,work.Y,work.Y+Math.Max(0,work.Height-value.Height)),Math.Min(value.Width,work.Width),Math.Min(value.Height,work.Height));
    public static PixelRect Dock(PixelRect main,double width,double height,PixelRect work,string side,double gap=8)
    {
        double x=side=="left"?main.X-width-gap:main.X+main.Width+gap;
        if(x<work.X||x+width>work.X+work.Width){double other=side=="left"?main.X+main.Width+gap:main.X-width-gap;if(other>=work.X&&other+width<=work.X+work.Width)x=other;}
        return Clamp(new(x,main.Y,width,height),work);
    }
    public static (PixelRect Main,PixelRect Companion) Beside(PixelRect main,double width,double height,PixelRect work,string side,double minimumMain,double minimumCompanion)
    {
        if(work.Width<minimumMain+minimumCompanion)return(main,Dock(main,width,height,work,side,0));
        width=Math.Min(width,work.Width-minimumMain);double mainWidth=Math.Min(main.Width,work.Width-width),total=mainWidth+width;
        double left=Math.Clamp(side=="left"?main.X-width:main.X,work.X,work.X+work.Width-total);
        var parent=Clamp(new(side=="left"?left+width:left,main.Y,mainWidth,main.Height),work);
        return(parent,Dock(parent,width,height,work,side,0));
    }
    public static PixelRect Popup(PixelRect work,double width,double height,string preset,int index,double? x=null,double? y=null)
    {
        double px=preset.Contains("left",StringComparison.Ordinal)?work.X+18:work.X+work.Width-width-18;
        double py=preset.StartsWith("top",StringComparison.Ordinal)?work.Y+18+index*(height+10):work.Y+work.Height-height-18-index*(height+10);
        if(preset=="center"){px=work.X+(work.Width-width)/2;py=work.Y+(work.Height-height)/2+index*(height+10);}
        if(preset=="custom"){px=x??px;py=(y??py)+index*(height+10);}
        return Clamp(new(px,py,width,height),work);
    }
}
