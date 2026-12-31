namespace LivingWorld.Sim;

// Theft among the land's own people: who is driven to it, what they take, and what comes of it. What is seen of it is in RealmFramesThieves.cs.

/// <summary>A household's store by night, goods off a stall, or a hand in a purse at the market.</summary>
public enum Lift : byte { Larder, Stall, Purse }
/// <summary>One theft: from which household, at whose stall or purse (-1 for a store), what went, who saw it (-1 nobody) and whether they were caught there and then.</summary>
public sealed record Theft(int Day, int Place, int Thief, int From, int Mark, Lift What, Ware Ware, float Amount, long Coins, int SeenBy, bool Taken);

public sealed partial class Soul
{
    /// <summary>How often they have stolen, how often they were caught at it, and the last day they were.</summary>
    public int Lifted, CaughtStealing, LastCaught = -100;
}

public sealed partial class Realm
{
    readonly List<Theft> _lifts = new();
    public IReadOnlyList<Theft> Lifts => _lifts;
    internal int Minder(Family f, int day)
    {
        int best = -1, least = 9;
        foreach (int i in f.Members)
        {
            var p = Souls[i]; if (!p.Grown(day) || p.Sick || f.Trip?.Who == i && f.Trip is not { Stays: >= 0, Homeward: false }) continue;
            int cost = f.Trip?.Who == i ? -1 : p.Doing == Doing.Rest ? 0 : p.AtHome ? 1 : 2; if (cost < least) { least = cost; best = i; }
        }
        return best;
    }

    /// <summary>Who is in the place today and free to go about it.</summary>
    bool AboutTown(Soul p) => p.Alive && p.Grown(Day) && p.Family >= 0 && p.Clan < 0 && !Away(p) && !p.Played && !p.Sick && p.Health >= 0.45 && p.Doing != Doing.Travel && Families[p.Family].Trip?.Who != p.Id && Families[p.Family].Went?.Who != p.Id && !IsPlayed(p.Id) && !Marches(p.Id) && !OnTheRoad(p.Id) && TrodToday(p.Id) == null;

    /// <summary>Who is pressed enough to risk it, and whose goods would be worth the risk.</summary>
    void Thieves()
    {
        _lifts.RemoveAll(x => x.Day < Day - 2);
        foreach (var s in Places) if (s.Families.Count > 1)
        {
            var m = s.Market; var here = s.Families.SelectMany(i => Families[i].Members).Select(i => Souls[i]).Where(AboutTown).ToList();
            int guards = here.Count(p => p.Calling == Job.Guard); bool busy = m.Seat == s.Id && m.Stalls.Count > 1 && (Day % 7 == MarketDay(m) || m.Stalls.Count + m.CameToday >= 5);
            foreach (var p in here)
            {
                if (p.Calling == Job.Guard || p.Acting == Job.Guard || Day - p.LastCaught < 16 || KeepsFor(p.Id)) continue;
                var f = Families[p.Family]; var a = p.Nature; double need = Pressed(p, f), nerve = (1 - a.Careful) * (0.3 + a.Restless) * (1 - 0.7 * a.Steady);
                if (need <= 0 || World.Own(p.Seed, Day, 743) >= 0.36 * need * nerve * nerve / (1 + 0.25 * guards)) continue;
                var what = m.Seat != s.Id ? Lift.Larder : busy && _rng.Chance(0.5) ? Lift.Purse : m.Stalls.Count > 0 && _rng.Chance(0.55) ? Lift.Stall : Lift.Larder;
                bool night = what == Lift.Larder, hungry = Larder(f) < 3 * Eats(f);
                double seen = 1 - Math.Pow(0.72, guards) * (night ? 0.9 : 0.7) / (1 + here.Count * (night ? 0.002 : 0.01));
                seen /= 1 + 0.12 * Math.Min(8, p.Lifted);
                Family? from = null; int mark = -1, ware = 0; float amount = 0; long coins = 0; double best = 0;
                foreach (int i in s.Families)
                {
                    var o = Families[i]; if (o == f || o.Gone || o.Place != s.Id) continue; int w = 0; float n = 0; long cash = 0; double value = 0;
                    if (what == Lift.Stall)
                    {
                        int index = m.Stalls.FindIndex(x => x.Family == i); if (index < 0) continue; w = (int)m.Stalls[index].Sells;
                        if (w >= (int)Ware.Building || Callings.Weighs[w] > 10) continue;
                        n = Math.Min(o.Stock[w], 1); value = n * m.Price[w];
                    }
                    else if (night)
                    {
                        if (!Roofed(o)) continue;
                        for (int k = 0; k < (int)Ware.Building; k++)
                        {
                            if (hungry && !Callings.Food((Ware)k)) continue;
                            float take = Math.Min(o.Stock[k], (int)(10 / Callings.Weighs[k])); double worth = take * m.Price[k]; if (worth > value) { w = k; value = worth; n = take; }
                        }
                    }
                    else { if (o.Coins < 3) continue; value = cash = Math.Clamp(o.Coins / 10, 3, 40); }
                    int id = what == Lift.Stall ? Minder(o, Day) : o.Members.FirstOrDefault(j => AboutTown(Souls[j]), -1);
                    if (id < 0 || !AboutTown(Souls[id]) || KeepsFor(id)) continue;
                    double gain = value * (1 - FeelingAbout(p, id)) * (0.5 + _rng.Unit());
                    if (gain > best) { best = gain; from = o; mark = night ? -1 : id; ware = w; amount = n; coins = cash; }
                }
                if (from == null || !_rng.Chance((1 - seen) * best / (best + (coins > 0 ? m.Plain : m.DaysPay)))) continue;
                var saw = here.Where(q => q != p && !Away(q)).OrderByDescending(q => q.Doing == Doing.Work && q.Acting == Job.Guard && NightWatch(q, Day) == night).ThenByDescending(q => q.Id == mark || q.Family == from.Id).FirstOrDefault();
                int seer = saw != null && _rng.Chance(seen) ? saw.Id : -1; bool taken = seer >= 0 && _rng.Chance(0.5 + 0.35 * seen);
                long price = coins + (long)Math.Ceiling(amount * m.Price[ware]); Thefts++; p.Lifted++; s.Stolen += 0.015 * price; s.AmongOwn += 0.015 * price;
                if (seer >= 0) { p.Thief++; foreach (int id in from.Members) Moves(Souls[id], p.Id, -0.5); }
                if (!taken) { from.Coins -= coins; f.Coins += coins; from.Stock[ware] -= amount; f.Stock[ware] += amount; }
                else
                {
                    Caught++; p.LastCaught = Day; p.CaughtStealing++; long fine = Math.Min(Math.Max(0, f.Coins), price); f.Coins -= fine; from.Coins += fine;
                    if ((fine < price || p.CaughtStealing >= 3) && (f.Members.TrueForAll(i => Souls[i].Years(Day) >= 14) || here.Any(q => q != p && q.Family == f.Id)) && s.Living && here.Any(q => q != p && !Away(q))) { p.Owes += price - fine; Jails(p, s, "theft"); }
                }
                _lifts.Add(new(Day, s.Id, p.Id, from.Id, mark, what, (Ware)ware, amount, coins, seer, taken));
                string where = night ? $"at the {NameOf(from)} family's larder" : what == Lift.Stall ? $"at {Souls[mark].Name}'s stall" : $"with a hand in {Souls[mark].Name}'s purse";
                Tell("theft", $"{p.Name} {(taken ? "is caught" : seer >= 0 ? "is seen stealing" : "steals unnoticed")} {where} in {s.Name}.", night ? 23 : 11);
            }
        }
    }
}
