using System.IO;
using System.Text.Json;
using MuTimer;

if(args.Length!=5||!int.TryParse(args[1],out int heroId)||heroId<0||heroId>0x7fff)
    throw new ArgumentException("Usage: CAPTURE_DIRECTORY HERO_ID HERO_NAME MAP NEW_OUTPUT_FILE");
string folder=Path.GetFullPath(args[0]),output=Path.GetFullPath(args[4]);
if(File.Exists(output))throw new IOException("Output already exists.");
var summary=JsonDocument.Parse(File.ReadAllText(Path.Combine(folder,"summary.json"))).RootElement;
if(!summary.GetProperty("complete").GetBoolean()||summary.GetProperty("error").ValueKind!=JsonValueKind.Null||summary.GetProperty("observer_error").ValueKind!=JsonValueKind.Null)
    throw new InvalidDataException("Capture did not finish cleanly.");
var tracker=new PacketKillTracker();var deaths=new List<PacketDeath>();
foreach(string line in File.ReadLines(Path.Combine(folder,"frames.jsonl")))
{
    var row=JsonSerializer.Deserialize<JsonElement>(line);long at=row.GetProperty("at").GetInt64();
    tracker.Context(new("offline-replay",heroId,args[2],-1,args[3],at));
    var death=tracker.Observe(Convert.FromHexString(row.GetProperty("hex").GetString()!),at);if(death is not null)deaths.Add(death);
}
var retained=File.ReadLines(Path.Combine(folder,"deaths.jsonl")).Select(line=>JsonSerializer.Deserialize<JsonElement>(line)).Select(row=>(At:row.GetProperty("at").GetInt64(),Victim:row.GetProperty("victim_id").GetInt32(),Killer:row.GetProperty("killer_id").GetInt32())).ToHashSet();
deaths=deaths.Where(row=>retained.Contains((row.at,row.victim_id,row.killer_id??-1))).ToList();
Directory.CreateDirectory(Path.GetDirectoryName(output)!);
using(var writer=new StreamWriter(new FileStream(output,FileMode.CreateNew,FileAccess.Write,FileShare.Read)))
    foreach(var death in deaths)writer.WriteLine(JsonSerializer.Serialize(death));
Console.WriteLine(JsonSerializer.Serialize(new{frames=summary.GetProperty("frames").GetInt64(),events=deaths.Count,selfDeaths=deaths.Count(row=>row.victim_is_self),namedSelfDeaths=deaths.Count(row=>row.victim_is_self&&row.killer is not null),unknownSelfDeaths=deaths.Count(row=>row.victim_is_self&&row.killer is null),kills=deaths.Count(row=>row.killer_is_self),output},new JsonSerializerOptions{WriteIndented=true}));
