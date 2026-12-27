using LivingWorld.Net; using LivingWorld.Sim; using System.Collections; using System.Reflection;
// A land in spring for pictures of a strip of one's own: port seed hour. Whoever sets their heart on land is put down on the ground they could have, and has seed.
const BindingFlags F=BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance; object Of(object o,string f)=>o.GetType().GetField(f,F)!.GetValue(o)!;
using var h=new Host(new HostOptions{Port=int.Parse(args[0]),Years=8,Seed=int.Parse(args[1]),SecondsPerHour=600},Console.WriteLine);
var fr=(RealmFrames)Of(h,"_frames"); int skip=int.Parse(args[2])-8; if(skip>0) fr.Skip(skip); typeof(Host).GetField("_now",F)!.SetValue(h,fr.Next());
IEnumerable<object> Guests()=>((IEnumerable)Of(h,"_guests").GetType().GetProperty("Values")!.GetValue(Of(h,"_guests"))!).Cast<object>(); void Go(object g,Point p)=>typeof(Host).GetMethod("Move",F)!.Invoke(h,new object[]{g,p});
var clock=System.Diagnostics.Stopwatch.StartNew(); double heart=-1, there=-1; bool put=false; var r=h.Realm;
var s=r.Places.Where(x=>x.Living).OrderByDescending(x=>x.People).First(); bool set=false;
while(clock.Elapsed.TotalSeconds<170){ double now=clock.Elapsed.TotalSeconds; h.Step(); Thread.Sleep(5); foreach(var g in Guests()){ var me=r.Settlers[(int)Of(g,"Id")-1];
  if(!set){ set=true; Go(g,new(s.Centre.X+3,s.Centre.Y)); me.Take(Ware.Grain,300); }
  if(me.HeartOn=="land"&&heart<0) heart=now;
  if(heart>0&&!put&&now>heart+14&&r.LandFor(me,new(s.Centre.X+3,s.Centre.Y)) is {} l){ put=true; Go(g,l.At); there=now; Console.WriteLine($"put down on ground to be had, day {r.Day%World.DaysPerYear}, season {r.Season}, price {r.GroundAt(me,l.At).Price}"); }
  if(put&&now>there+30&&there>0){ there=-1; var at=r.HoldingOf(me) is {Strips.Count:>0} o?o.Strips[0]:null; Console.WriteLine(at!=null?"taken through the page":"taken by the rule"); at??=r.TakeGround(me,r.LandFor(me,s.Centre)!.Value.At); typeof(Croft).GetProperty("Rough")!.SetValue(at,0.0); Go(g,at!.At); } } }
