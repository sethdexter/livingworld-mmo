using LivingWorld.Sim;
int from=int.Parse(args[0]),to=int.Parse(args[1]),years=int.Parse(args[2]); bool on=args[3]!="off"; bool v=args.Length>4;
Parallel.For(from,to+1,new ParallelOptions{MaxDegreeOfParallelism=4},seed=>{
 try{
 var r=new Realm(new RealmOptions{Seed=seed,Coaches=on}); long coins0=r.CountCoins(); var sb=new System.Text.StringBuilder(); int maxc=0; double cd=0;
 for(int d=0;d<years*120;d++){ r.StepDay(); if(r.CoachList.Count>maxc)maxc=r.CoachList.Count; cd+=r.CoachList.Count;
  if(v&&(d+1)%240==0){ int[] rs=new int[3]; foreach(var w in r.Wayfarers) rs[(int)w.Reason]++; sb.AppendLine($"   y{(d+1)/120} people {r.Souls.Count(p=>p.Alive&&p.Clan<0)} foot {r.WentOnFoot} coach {r.WentByCoach} stay {r.StayedForWant} coaches {r.CoachList.Count} gone {r.CoachesGivenUp} away {r.Wayfarers.Count} kin/trade/heal {rs[0]}/{rs[1]}/{rs[2]}  coachmen {r.Souls.Count(p=>p.Alive&&p.Calling==Job.Coachman)}  best {r.Markets.Max(m=>r.Coaching(r.Places[m.Seat])/m.DaysPay):0.00} dp");
    foreach(var c in r.CoachList) sb.AppendLine($"      {r.Places[c.Home].Name} h{r.KeeperOf(c).Horses} runs {c.Runs} carried {c.Carried} since {c.Begun} km {c.Driven/1000:0} fare/km {c.Fare:0} in {c.Brings:0} out {c.Costs:0} dp {r.Places[c.Home].Market.DaysPay:0} worn {r.WearOf(c):0.00} fares {c.Fares} corn {c.Corn} mend {c.Mending} coins {r.KeeperOf(c).Coins}"); }
 }
 lock(typeof(Console)) Console.WriteLine($"land {seed} people {r.Souls.Count(p=>p.Alive&&p.Clan<0)} foot {r.WentOnFoot} coach {r.WentByCoach} stay {r.StayedForWant} coaches now {r.CoachList.Count} max {maxc} mean {cd/years/120:0.0} gone {r.CoachesGivenUp}\n{sb}");
 }catch(Exception e){lock(typeof(Console))Console.WriteLine($"land {seed} {e}");}
});
