using MuTimer;
using System.Text.Json;

int checks=0;
void Check(bool value,string name){if(!value)throw new Exception(name);Console.WriteLine("PASS "+name);checks++;}
JsonElement Json(object value)=>JsonSerializer.SerializeToElement(value);
JsonElement State(object notification)=>Json(new{schemaVersion=2,settings=new{leadSeconds=180,audio=false},eventSettings=new{enabled=new[]{"blood-castle"},leadSeconds=180,overrides=new{}},history=Array.Empty<object>(),timers=new[]{new{id="boss-map",eventId="7947a114-4130-423a-8b9a-6427038ed0df",name="Ancient Lord E",map="Dungeon 1",server="main",alertAt=1000000L}},companion=new{notifications=notification}});
var policy=new PickupOptions(true,new HashSet<string>{"jewel-bless"},700,2400,2,true);
Check(policy.SamePolicy(new(true,new HashSet<string>{"jewel-bless"},700,2400,2,true)),"unrelated saves retain an equivalent pickup policy");
Check(!policy.SamePolicy(policy with{RetryMs=3000}),"real pickup timing changes invalidate a policy");
var hero=new WorldPoint(100,100,0);var drops=new[]{new GroundDrop(0,1,0,"Ordinary item",true,new(140,100,0)),new GroundDrop(1,2,0,"Jewel of Bless",true,new(110,100,0))};
Check(ValuableItems.Decide(policy,hero,drops,true,true,true,false,false,false).Status=="blocked-item","filters never skip the native first drop to collect another item");
Check(ValuableItems.Decide(policy with{UseFilters=false},hero,drops,true,true,true,false,false,false).Drop?.Slot==0,"explicit unfiltered mode follows native first-slot pickup");
Check(ValuableItems.Decide(policy with{Radius=.5},hero,new[]{drops[0] with{Position=new(170,100,0)}},true,true,true,false,false,false).Status=="outside-radius","configured radius cannot accidentally collect an out-of-radius native target");
var session=new PickupSession();session.Attempt(new(true,true,false),1000,1000,policy,"Jewel of Bless");
Check(session.NextAttempt==3400&&session.Attempts==1&&session.Requests==0,"unconfirmed input backs off without claiming inventory acquisition");
session.Attempt(new(true,true,true),4000,4000,policy,"Jewel of Bless");
Check(session.NextAttempt==4700&&session.Requests==1,"observed request uses the configured interval");
for(int i=0;i<200;i++)session.Transition(i.ToString(),i);var wire=Json(session.Wire(4000));
Check(wire.GetProperty("log").GetArrayLength()<=60&&!wire.GetProperty("inventory_confirmation_available").GetBoolean(),"pickup diagnostics stay bounded and label their actual verification level");
var state=State(new{bossWarnings=new[]{900,300,60,0},repeat=false});var delivered=new HashSet<string>();
var first=ReminderPlanner.Bosses(state,1000000-900000,delivered);
Check(first.Count==1&&first[0].Body.Contains("Main"),"multiple warnings create a scoped first notification");
delivered.Add(first[0].Key);Check(ReminderPlanner.Bosses(state,1000000-900000,delivered).Count==0,"a delivered warning is not replayed");
Check(ReminderPlanner.Bosses(state,1000000-300000,delivered).Count==1,"later warning remains independent of earlier delivery");
Check(ReminderPlanner.Bosses(state,1000000+120000,delivered).Count==0,"expired reminders do not burst after a long restart");
var repeating=State(new{bossWarnings=new[]{900,300},repeat=true,repeatSeconds=120,repeatLimit=2});
var repeat=ReminderPlanner.Bosses(repeating,1000000-780000,new());Check(repeat.Count==1&&repeat[0].Key.EndsWith("repeat=1"),"repeats have distinct bounded delivery identities");
Check(ReminderPlanner.Bosses(repeating,1000000-660000,new()).Count==0,"repeats stop after their configured limit");
Check(ReminderPlanner.Bosses(repeating,1000000-300000,new()).Single().Key.Contains("lead=300"),"next warning replaces the older repeat stage");
Check(ReminderPlanner.Bosses(State(new{bossWarnings=new[]{180},bossDisabled=new[]{"boss-map"}}),1000000-180000,new()).Count==0,"per-boss reminder disable is respected");
var quiet=State(new{quietEnabled=true,quietStart="23:00",quietEnd="07:00"});
Check(CompanionConfig.Quiet(quiet,new DateTimeOffset(2026,10,13,22,30,0,TimeSpan.Zero)),"quiet hours cross midnight in Riga time");
Check(!CompanionConfig.Quiet(quiet,new DateTimeOffset(2026,10,13,12,0,0,TimeSpan.Zero)),"daytime reminders are outside quiet hours");
var temporary=Path.Combine(Path.GetTempPath(),"mutimer-modern-"+Guid.NewGuid());Directory.CreateDirectory(temporary);
try{Storage.SaveAlerts(Path.Combine(temporary,"alerts.json"),delivered);var persisted=Storage.LoadAlerts(Path.Combine(temporary,"alerts.json"));Check(!persisted.Blocked&&persisted.Keys.SetEquals(delivered),"new multi-warning delivery keys survive restart intact");}finally{Directory.Delete(temporary,true);}
bool rejected=false;try{Storage.Validate(State(new{bossWarnings=new[]{10,10}}));}catch{rejected=true;}Check(rejected,"duplicate warning configuration is rejected before persistence");
var work=new PixelRect(-1920,0,1920,1080);var dock=CompanionLayout.Dock(new(-1500,100,1000,700),370,690,work,"right");
Check(dock.X>=work.X&&dock.X+dock.Width<=0,"companion docking stays inside a negative-coordinate monitor");
var popup=CompanionLayout.Popup(work,350,200,"bottom-right",2);
Check(popup.X==-368&&popup.Y==442,"stacking uses the selected monitor's work area");
var custom=CompanionLayout.Popup(work,350,200,"custom",0,100000,-100000);
Check(custom.X==-350&&custom.Y==0,"saved custom notification positions recover safely on changed displays");
var sideBySide=CompanionLayout.Beside(new(143,40,1080,760),370,690,new(0,0,1366,768),"right",740,300);Check(sideBySide.Companion.X>=sideBySide.Main.X+sideBySide.Main.Width&&sideBySide.Companion.X+sideBySide.Companion.Width<=1366,"docking fits beside the main window on a smaller monitor without embedding or overlap");
var prune=new HashSet<string>{"boss|x|at=1000000|lead=60|repeat=0","legacy-key"};ReminderPlanner.Prune(prune,1060001);Check(prune.SetEquals(new[]{"legacy-key"}),"expired timestamped delivery keys are bounded while legacy history remains compatible");
var input=new FakeInput();var pickup=new StationaryPickup(input);using var cancellation=new CancellationTokenSource();
var firstPulse=pickup.Pulse(1,cancellation.Token,()=>true,()=>(0,-1),0);
var competing=await pickup.Pulse(1,CancellationToken.None,()=>true,()=>(0,-1),0);
Check(!competing.Sent&&input.Down==1,"concurrent pickup pulses never produce duplicate key-down input");
cancellation.Cancel();try{await firstPulse;}catch(OperationCanceledException){}
Check(input.Up==1&&!pickup.Pressing,"cancellation releases Space and resets the pulse gate");
var secondInput=new FakeInput{Foreground=false};var paused=await new StationaryPickup(secondInput).Pulse(1,CancellationToken.None,()=>true,()=>(0,-1),0);
Check(!paused.Sent&&secondInput.Down==0,"losing foreground prevents normal input before any key-down");
var ackInput=new FakeInput();var ack=await new StationaryPickup(ackInput).Pulse(1,CancellationToken.None,()=>true,()=>(2,7),7);
Check(ack.Sent&&ack.RequestObserved&&ackInput.Up==1,"an observed request terminates the pulse and releases Space");
Console.WriteLine($"{checks}/{checks} modernization model checks passed. Native windows and live input require Windows verification.");

sealed class FakeInput : IPickupInput
{
 public bool Foreground=true;public int Down,Up;
 public bool IsForeground(int pid)=>Foreground;
 public bool UserKeysHeld()=>false;
 public bool SendSpace(bool up){if(up)Up++;else Down++;return true;}
}
