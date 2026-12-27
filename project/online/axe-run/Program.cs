using LivingWorld.Net; using LivingWorld.Sim; using System.Collections; using System.Reflection;
// A land for pictures of felling: port seed hour. Whoever joins is put down in a wood near a village, with a bot that cuts wood beside them.
const BindingFlags F=BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance; object Of(object o,string f)=>o.GetType().GetField(f,F)!.GetValue(o)!;
using var h=new Host(new HostOptions{Port=int.Parse(args[0]),Years=8,Seed=int.Parse(args[1]),SecondsPerHour=600},Console.WriteLine);
var fr=(RealmFrames)Of(h,"_frames"); int skip=int.Parse(args[2])-8; if(skip>0) fr.Skip(skip); typeof(Host).GetField("_now",F)!.SetValue(h,fr.Next());
IEnumerable<object> Guests()=>((IEnumerable)Of(h,"_guests").GetType().GetProperty("Values")!.GetValue(Of(h,"_guests"))!).Cast<object>(); void Go(object g,Point p)=>typeof(Host).GetMethod("Move",F)!.Invoke(h,new object[]{g,p});
var clock=System.Diagnostics.Stopwatch.StartNew(); double last=0,next=0; var r=h.Realm; using var bot=new Visit("127.0.0.1",int.Parse(args[0])); bool set=false; int turn=0; float face=0; int cuts=0; Point its=default;
var s=r.Places.Where(x=>x.Living).OrderByDescending(x=>x.People).First();
while(clock.Elapsed.TotalSeconds<170){ double now=clock.Elapsed.TotalSeconds; h.Step(); bot.Step(now-last); last=now; Thread.Sleep(5); if(Guests().Count()<2) continue;
  if(!set){ set=true; next=now+5; var f=(Frame)Of(h,"_now"); int c=Enumerable.Range(0,f.Trees.Length).Where(i=>r.Land.Trees[i]>150&&Land.Round(Land.Middle(i),25).All(k=>r.Land.Trees[k]>90)&&!r.ByWater(Land.Middle(i))).OrderBy(i=>Map.Distance(Land.Middle(i),s.Centre)).First(); var at=Land.Middle(c); foreach(var g in Guests()) Go(g,(int)Of(g,"Id")==bot.Me?its=new(at.X+9,at.Y+3):at); Console.WriteLine($"put down {Map.Distance(at,s.Centre):0} m from {s.Name}"); }
  if(now>next){ next=now+1.2; if(bot.Stands.Doing==Busy.Fell) { if(++cuts%2==0) bot.Do("cut:0"); face+=0.9f; bot.Stand(its,0,face,Gait.Stand); } else { turn++; its=new(its.X+(turn%2==0?2:-1.5),its.Y+(turn%3==0?1.5:-0.7)); bot.Stand(its,0,face,Gait.Stand); bot.Do(FormattableString.Invariant($"tree:2:{its.X}:{its.Y}")); } } }
