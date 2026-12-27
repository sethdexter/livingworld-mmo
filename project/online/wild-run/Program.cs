using LivingWorld.Net; using LivingWorld.Sim; using System.Collections; using System.Reflection;
// A land for pictures of wolves and boar: port seed hour. Whoever joins is put down by a boar, and once that is dead or gone by a hungry pack, with a bot beside them that lends a hand.
const BindingFlags F=BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance; object Of(object o,string f)=>o.GetType().GetField(f,F)!.GetValue(o)!;
using var h=new Host(new HostOptions{Port=int.Parse(args[0]),Years=8,Seed=int.Parse(args[1]),SecondsPerHour=600,Wolves=true},Console.WriteLine);
var fr=(RealmFrames)Of(h,"_frames"); int skip=int.Parse(args[2])-8; if(skip>0) fr.Skip(skip); typeof(Host).GetField("_now",F)!.SetValue(h,fr.Next());
IEnumerable<object> Guests()=>((IEnumerable)Of(h,"_guests").GetType().GetProperty("Values")!.GetValue(Of(h,"_guests"))!).Cast<object>(); void Go(object g,Point p)=>typeof(Host).GetMethod("Move",F)!.Invoke(h,new object[]{g,p});
var clock=System.Diagnostics.Stopwatch.StartNew(); double last=0,next=0,at0=0; var r=h.Realm; int stage=0,boar=-1; Pack? pack=null;
while(clock.Elapsed.TotalSeconds<230){ double now=clock.Elapsed.TotalSeconds; h.Step(); last=now; Thread.Sleep(5); if(Guests().FirstOrDefault() is not {} g) continue; var me=r.Settlers[(int)Of(g,"Who")]; if(me.Health is >0 and <45) me.Restore(100); int hour=((Frame)Of(h,"_now")).Hour;
  if(stage==0){ stage=1; at0=now; var s=r.Places.Where(x=>x.Living).OrderByDescending(x=>x.People).First().Centre; var c=r.Creatures(s,2500,hour).Where(x=>Realm.IsBoar(x.Id)&&r.BoarStands(x.Id)&&!r.Land.Wet(new(x.At.X+11,x.At.Y))).OrderBy(x=>Map.Distance(x.At,s)).First(); boar=c.Id; Go(g,new(c.At.X+11,c.At.Y)); Console.WriteLine($"put down by a boar {Map.Distance(c.At,s):0} m from the village; {r.Packs.Count} packs of {string.Join(" ",r.Packs.Select(p=>p.Wolves.Count))}"); }
  if(stage==1&&(now>at0+80||me.BoarKilled>0&&next==0)){ if(next==0) next=now+12; }
  if(stage==1&&next>0&&now>next){ stage=2; me.Restore(100); pack=r.Packs.Where(p=>p.Wolves.Count is 3 or 4).FirstOrDefault()??r.Packs[0]; pack.Fed=0.1; var c=r.Creatures(pack.At,1600,hour).First(x=>x.Pack==pack.Id); Go(g,new(c.At.X+38,c.At.Y)); Console.WriteLine($"put down by a pack of {pack.Wolves.Count}, health {me.Health}, boar killed {me.BoarKilled}, meat {me.Has(Ware.Meat)}"); } }
Console.WriteLine("time is up");
