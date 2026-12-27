using LivingWorld.Net; using LivingWorld.Sim; using System.Collections; using System.Reflection;
// A land for pictures of asking people for work: port seed. Whoever joins is put down by a well, where there is nothing to ask; once they have said something, beside somebody who stands about;
// and, once they have asked the way to a household, where the arrow leads. What they do in each place they do with the keys and buttons anybody has.
const BindingFlags F=BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance; object Of(object o,string f)=>o.GetType().GetField(f,F)!.GetValue(o)!;
using var h=new Host(new HostOptions{Port=int.Parse(args[0]),Years=3,Seed=int.Parse(args[1]),SecondsPerHour=600,Wolves=true},Console.WriteLine); var r=h.Realm; var fr=(RealmFrames)Of(h,"_frames");
IEnumerable<object> Guests()=>((IEnumerable)Of(h,"_guests").GetType().GetProperty("Values")!.GetValue(Of(h,"_guests"))!).Cast<object>(); void Go(object g,Point p)=>typeof(Host).GetMethod("Move",F)!.Invoke(h,new object[]{g,p}); bool Solid(Point p)=>(bool)typeof(Host).GetMethod("Solid",F)!.Invoke(h,new object[]{p})!;
Point Beside(Point p,double far)=>Enumerable.Range(0,60).Select(i=>new Point(p.X+(far+i*0.03)*Math.Cos(i*2.4),p.Y+(far+i*0.03)*Math.Sin(i*2.4))).FirstOrDefault(q=>!Solid(q),p);
// An hour of the day at which somebody stands about in the open, in a village where a household under a roof wants something and whose well is not at anybody's door.
var probe=r.Settle(0); Settlement? s=null; Point well=default, stands=default; Frame f=(Frame)Of(h,"_now");
for(int hour=0;hour<72&&s==null;hour++){ f=fr.Next(); if(f.Hour is <9 or >16) continue;
  foreach(var v in r.Places.Where(p=>p.Living)){ var told=r.Hearsay(probe,v.Id); if(told.Count==0||!Realm.Roofed(r.Families[told[0].Job.Client])||told[0].No!=null) continue;
    // By the well, out of reach of the stalls and doors about it and of whoever stands there.
    var seen=Enumerable.Range(0,f.Count).SelectMany(i=>new[]{0,0.04,0.08,0.12,0.16,0.2,0.25}.Select(part=>f.Walkers[i].At(part,out var q,out _,out _)?(Point?)q:null)).Where(q=>q!=null).Select(q=>q!.Value).ToList();
    var wells=f.Works.Where(w=>w.Plan=="well"&&r.PlaceAt(w.Place.At)?.Id==v.Id).SelectMany(w=>Enumerable.Range(0,36).Select(i=>new Point(w.Place.At.X+(1.6+i/12*0.5)*Math.Cos(i*Math.PI/6),w.Place.At.Y+(1.6+i/12*0.5)*Math.Sin(i*Math.PI/6))))
      .Where(q=>!Solid(q)&&!r.Houses.Exists(x=>x.Household>=0&&Map.Distance(x.Pitch.Door,q)<3.8)&&!f.Counters.Any(c=>Map.Distance(c.At,q)<4.8)&&!seen.Any(o=>Map.Distance(o,q)<3.4)).ToList(); if(wells.Count==0) continue;
    for(int i=0;i<f.Count&&s==null;i++){ var w=f.Walkers[i]; if(w.Path!=null||r.Souls[w.Id] is not {Alive:true,Clan:<0,Family:>=0} p||p.Years(r.Day)<16||!w.At(0.05,out var at,out _,out _)||r.PlaceAt(at)?.Id!=v.Id) continue;
      if(f.Counters.Any(c=>Map.Distance(c.At,at)<7)||p.Family==told[0].Job.Client||Map.Distance(at,r.CalledAt(r.Families[told[0].Job.Client]))<25) continue; s=v; well=wells[0]; stands=at; Console.WriteLine($"day {f.Day} hour {f.Hour}: {v.Name}, {v.People} people; {p.Name} stands {Map.Distance(at,well):0} m from the well; best paid: {told[0].Job.Text} {told[0].Job.Pay}"); } } }
if(s==null){ Console.WriteLine("no village with somebody to ask"); return; } typeof(Host).GetField("_now",F)!.SetValue(h,f); typeof(Host).GetField("_hasReady",F)!.SetValue(h,false);
var clock=System.Diagnostics.Stopwatch.StartNew(); int stage=0; double asked=0, breath=9;
while(clock.Elapsed.TotalSeconds<200){ h.Step(); Thread.Sleep(5); double now=clock.Elapsed.TotalSeconds; if(Guests().FirstOrDefault() is not {} g) continue; var deals=Of(g,"Deals"); int to=(int)deals.GetType().GetField("_toDoor",F)!.GetValue(deals)!;
  // They say something once they have seen that the well has nothing to tell: that is when they are put beside somebody.
  double says=(double)Of(g,"Says"); bool spoke=says<breath-0.5; breath=says;
  if(stage==0){ stage=1; Go(g,well); Console.WriteLine($"{now:0}: put down by the well"); }
  else if(stage==1&&spoke){ stage=2; Go(g,Beside(stands,1.5)); Console.WriteLine($"{now:0}: put beside somebody"); }
  else if(stage==2&&to>=0){ if(asked==0) asked=now; if(now>asked+6){ stage=3; var fam=r.Families[to]; Go(g,Beside(r.CalledAt(fam),0.3)); Console.WriteLine($"{now:0}: put where the {r.NameOf(fam)} family is called on, {(Realm.Roofed(fam)?"a door":"no door of their own")}"); } } }
