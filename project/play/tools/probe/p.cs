using LivingWorld.Sim;
foreach (int seed in new[]{1,2,3,4}) { var a=new Realm(new RealmOptions{Seed=seed,Wolves=true}); a.RunDays(World.DaysPerYear*8); var kept=Keeping.Write(new Kept{Land=new RealmFrames(a),You=a.Settle(600)});
 foreach(var S in a.Places.Where(p=>p.Living&&p.Market.Seat==p.Id).OrderByDescending(p=>p.People).Take(2)) foreach(var job in new[]{Job.Butcher,Job.Baker,Job.Brewer,Job.Miller,Job.Sawyer,Job.Shoemaker}) {
 string line=$"{seed} {S.Name,-10} {job,-9}";
 foreach(bool stall in new[]{false,true}) { var k=Keeping.Read(kept); var r=((RealmFrames)k.Land).Realm; var me=k.You!; r.SetHeart(me,stall?"stall":"trade"); var start=r.Places[S.Id]; var at=start.Centre; me.Take(Ware.Hammer,1); var craft=Callings.Of(job)!; Bench? bench=null; for(int i=0;i<900&&bench==null;i++){ double q=6+i*.3; bench=r.BeginShop(me,new Point(at.X+q*Math.Cos(i*2.4),at.Y+q*Math.Sin(i*2.4)),job);} if(bench==null){line+=" no room"; break;}
  for(int d=0;d<9&&!bench.Gear.Ready;d++){ foreach(var (w,n) in craft.Kit) if(d==0)me.Take(w,(int)Math.Ceiling(n)); while(r.WorkShop(me,bench.At).Done){} me.Take(Ware.Grain,1); r.StepDay(); } long c0=me.Coins; int idle=0,opened=0,gave=0; if(!bench.Gear.Ready){line+=" not ready";break;}
  for(int d=0;d<30;d++){ if(me.Has(Ware.Grain)<2) foreach(var i in r.Places.OrderBy(p=>Map.Distance(p.Centre,at)).Take(3).SelectMany(p=>p.Families)){ var q=r.Dealing(me,i).FirstOrDefault(x=>x.Sells&&x.What==Ware.Grain); if(q.Count>=6&&q.Price*6<=me.Coins){ r.BuyFrom(me,i,Ware.Grain,6); break; } }
   var done=new HashSet<string>(); string last=""; int stuck=0; at=start.Centre;
   for(int st=0;st<40&&stuck<2;st++){ var ps=r.Prospects(me,at,9,12); var p=ps.FirstOrDefault(p=>p.Id=="stall.best"&&!done.Contains(p.What))??ps.FirstOrDefault(p=>p.Id=="craft.day.best")??ps.FirstOrDefault(p=>p.Id=="sell.here.best"); if(p==null)break; at=p.At; string was=$"{me.Coins} {me.Weight:0.0} {me.DayLeft(r.Day):0.00}"; var b=r.Booths.FirstOrDefault(b=>b.Keeper==me&&b.Stands); var f=r.Families.Where(f=>!f.Gone).OrderBy(f=>Map.Distance(Realm.Roofed(f)?f.Home!.Pitch.Door:r.HomeOf(f),p.At)).First();
    if(p.Id=="stall.best"&&!p.What.StartsWith("Buy")) done.Add(p.What);
    if(p.What.StartsWith("Buy")){ var ws=p.What.Split(' '); int.TryParse(ws[1],out int n); foreach(var w in Enum.GetValues<Ware>()) if(!Callings.Service(w)&&n>0&&p.What.Contains($" {Realm.Counted(n,w)} ")){ r.BuyFrom(me,f.Id,w,n); break; } }
    else if(p.What.StartsWith("Take a")){ if(r.OpenBooth(me,start.Id)!=null)opened++; }
    else if(p.What.StartsWith("Find s")){ r.MoveCoins(b!,Math.Min(me.Coins,200)); r.HireClerk(b!); }
    else if(p.What.StartsWith("Put your")) { foreach(var w in Enum.GetValues<Ware>()) if(!Callings.Service(w)&&me.Has(w)>0&&p.What.Contains(Realm.Named(w))) { r.Shelve(b!,w,r.ToSpare(me,w)); r.SetAsk(b!,w,r.GoesFor(start.Market,w)); } }
    else if(p.What.StartsWith("Fetch")&&p.What.Contains("coins")) r.MoveCoins(b!,-p.Pay);
    else if(p.What.StartsWith("Give up")) { r.CloseBooth(b!); gave++; }
    else if(p.What.StartsWith("Work as")||p.What.StartsWith("Put ")) r.WorkShop(me,bench.At);
    else if(p.What.StartsWith("Sell")) foreach(var x in r.Dealing(me,f.Id).Where(x=>!x.Sells&&p.What.Contains(Realm.Named(x.What))).ToList()) r.SellTo(me,f.Id,x.What,Math.Min(x.Count,me.Has(x.What)));
    if(was==$"{me.Coins} {me.Weight:0.0} {me.DayLeft(r.Day):0.00}"&&p.Id!="stall.best")stuck++; else stuck=0; }
   if(me.DayLeft(r.Day)>.9)idle++; r.StepDay(); }
  var bb=r.Booths.Where(b=>b.Keeper==me&&b.Stands).ToList(); line+=$" | {(stall?"stall":"doors")}: {c0} -> {me.Coins}{(bb.Count>0?$"+till {bb.Sum(b=>b.Till)}":"")}, idle {idle}{(stall?$", opened {opened} gave up {gave}":"")}"; }
 Console.WriteLine(line); } }
