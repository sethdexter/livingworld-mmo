namespace LivingWorld.Sim;

public sealed partial class Soul
{
    /// <summary>The band they live with out by the road, by its number among the clans, or -1. One of the land's people keeps their household all the while.</summary>
    public int Gang = -1;
    /// <summary>What they did before they went to the road, and go back to when it is over.</summary>
    internal Job Left;
    /// <summary>What they have taken from people and not answered for, in coins, how many they have killed at it, and how often they have been caught stealing.</summary>
    public long Owes; public int Killings, Thief;
    /// <summary>The place that holds them, or -1; the day they are let go; and the day they are heard, where there is something to hear.</summary>
    public int Jail = -1, FreeOn, HeardOn = -1, JailedOn = -1;
}

public sealed partial class Clan
{
    /// <summary>People and not trolls: a band of robbers, who live off the road and off nothing else for long.</summary>
    public bool Folk;
    /// <summary>The road they watch, by the two places it joins.</summary>
    public int RoadA = -1, RoadB = -1;
    /// <summary>What they have taken and not yet got rid of, ware by ware.</summary>
    public float[] Loot = new float[Callings.Wares];
    /// <summary>What the road has lately brought them in a day, in coins; what it brought today; the day they came to this road; and the day a village last went out against them.</summary>
    public double Takes, Today; public int CameOn, Hunted = -999;
    /// <summary>They keep off the road until this day.</summary>
    public int LowUntil;
    /// <summary>Who goes to a village today with goods or for food, and to which. Nobody and nowhere: -1.</summary>
    public int Runner = -1, RunsTo = -1;
    /// <summary>Other bands they have an understanding with, by number, and until what day.</summary>
    internal readonly Dictionary<int, int> Peace = new();
    /// <summary>Played people who are of the band, and the one who leads it, if any.</summary>
    public readonly List<Settler> With = new(); public Settler? Leader;
}

public sealed partial class Settlement
{
    /// <summary>What robbers on the roads have been costing the people of this place, by the day, in coin.</summary>
    internal double Robbed;
}

/// <summary>How it went when robbers stepped out in front of somebody.</summary>
public enum HoldupEnd : byte { Yields, Robbed, BeatsThemOff }
/// <summary>Somebody stopped on the road on a day: how far along their way of that day it was, who stopped them, and how it ended.</summary>
public sealed record Holdup(int Day, int Clan, int Victim, double Along, Point At, IReadOnlyList<int> Robbers, IReadOnlyList<int> Beside, HoldupEnd End, bool Killed);

/// <summary>
/// Robbers. Nobody is placed on a road and there is no number of them anywhere: every so often each grown person weighs what the road past
/// their village would bring against what an honest day does, by how pressed they are and by what they are like. Whoever goes makes a camp in the woods
/// by a road that is worth watching, or joins those who are there already. What they take is what people had on them. They have to
/// eat, find somebody who will buy, and send something home, and they go home themselves when they have enough, or when it does not pay.
/// </summary>
public sealed partial class Realm
{
    /// <summary>What passes on the road between two places, as somebody lying beside it would count it: coins' worth a robber could have had, by the day.</summary>
    internal readonly Dictionary<(int, int), double> _passes = new();
    readonly List<Holdup> _holdups = new();
    /// <summary>Who was stopped on the roads in the last days.</summary>
    public IReadOnlyList<Holdup> Holdups => _holdups;
    /// <summary>How many of the land's people have taken to the road since it began, and how many of them came home by themselves.</summary>
    public int TookToTheRoad, CameHome;
    /// <summary>A robber fights better than somebody with a farm to go back to, and worse than a guard.</summary>
    const double RobberStrength = 0.95;
    /// <summary>The part of a load and of a purse that goes when it is handed over, and when it is taken.</summary>
    const double Handed = 0.3, ByForce = 0.75, PurseHanded = 0.08, PurseBeaten = 0.2;
    /// <summary>How near their own village people know the woods well enough to live in them.</summary>
    const double KnowsWoods = 9000;

    /// <summary>Whether somebody is away from home for good or for long: with a band, or held.</summary>
    public bool Away(Soul p) => p.Gang >= 0 || p.Jail >= 0;
    static (int, int) RoadOf(int a, int b) => (Math.Min(a, b), Math.Max(a, b));
    /// <summary>What they are called.</summary>
    public static string They(Clan c) => c.Folk ? "robbers" : "trolls";
    static double BladeOf(Clan c) => c.Folk ? RobberStrength : TrollStrength;
    public Clan? GangOf(Soul p) => p.Gang >= 0 ? Clans[p.Gang] : null;

    void Passed(int from, int to, double worth) { if (from != to && worth > 0) { var k = RoadOf(from, to); _passes[k] = _passes.GetValueOrDefault(k) + worth * 0.03; } }
    static double WorthOf(float[] load, Market m) { double sum = 0; for (int w = 0; w < (int)Ware.Building; w++) sum += load[w] * m.Price[w]; return sum; }

    // ---- the morning ----

    /// <summary>Whoever is with a band or held is about that today and nothing else.</summary>
    void GangsRise()
    {
        foreach (var k in _passes.Keys.ToArray()) if ((_passes[k] *= 0.97) < 1) _passes.Remove(k);
        _holdups.RemoveAll(h => h.Day < Day - 2); foreach (var s in Places) s.Robbed *= 0.985;
        foreach (var c in Clans) foreach (int i in c.Members) if (Souls[i] is { Gang: >= 0 } p) Held(p);
        JailDay(); EscortsDay(); FollowsDay();
        void Held(Soul p) { p.Taken = Day; p.ThinkDay = Day + 5; p.Doing = Doing.Rest; p.Acting = Job.None; p.AtHome = false; p.At = default; p.For = -1; }
    }

    // ---- who goes ----

    /// <summary>How pressed somebody is, from 0 to 1: hunger, an empty purse, and nobody who will give work to a thief.</summary>
    double Pressed(Soul p, Family f)
    {
        var m = Places[f.Place].Market; double purse = f.Coins / (4.0 * m.DaysPay * Math.Max(1, Adults(f)));
        return Math.Clamp(Math.Max(Math.Max(2.5 * f.Hunger, 0.6 * f.Short), 0.55 * (1 - purse)) + 0.1 * Math.Min(3, p.Thief), 0, 1);
    }
    /// <summary>What the road would have to bring in a day before this one would live by it, in coins: more than they earn, and then as much as it is against their nature and as they have to lose by it.</summary>
    double HoldsBack(Soul p, Family f)
    {
        var m = Places[f.Place].Market; double pressed = Pressed(p, f), earns = f.Income / Math.Max(1, Adults(f)); int young = f.Members.Count(i => Souls[i].Years(Day) < 14);
        double conscience = 0.6 + 2 * p.Nature.Careful + (p.Spouse >= 0 ? 0.4 : 0) + 0.2 * young + 0.5 * p.Nature.Steady;
        // And as they have seen others brought back bound.
        return earns * (1 - 0.4 * pressed) + m.DaysPay * (conscience * (1 - pressed) * (1 - 0.6 * pressed) + 0.5 * BroughtBack(f.Place));
    }
    int BroughtBack(int place) { int n = 0; foreach (int i in _held) if (Souls[i].Jail == place || Families[Souls[i].Family].Place == place) n++; return Math.Min(4, n); }
    /// <summary>Those who are held now.</summary>
    readonly List<int> _held = new(); public IReadOnlyList<int> HeldNow => _held.FindAll(i => Souls[i] is { Alive: true, Jail: >= 0 });
    bool CouldGo(Soul p, bool asked = false)
    {
        if (!p.Alive || p.Clan >= 0 || p.Family < 0 || Away(p) || p.Played || p.Sick || p.Health < 0.45 || p.Years(Day) is < World.OfAge or > 52 || p.Taken == Day && !asked || _settlers.Exists(s => s.Soul == p.Id)) return false;
        if (p.Calling is Job.Guard or Job.Coachman or Job.Merchant or Job.Innkeeper or Job.Priest or Job.Healer || KeepsFor(p.Id) || Marches(p.Id) || OnTheRoad(p.Id) || OnHire(p.Id)) return false;
        var f = Families[p.Family]; return f.Trip == null && !(Adults(f) < 2 && f.Members.Count > 1);       // nobody leaves children alone
    }

    void WhoTurns()
    {
        if (_passes.Count == 0) return;
        for (int id = Day % 10; id < Souls.Count; id += 10)
        {
            var p = Souls[id]; if (!CouldGo(p)) continue; var f = Families[p.Family]; var home = Places[f.Place].Centre;
            (int, int) road = default; double most = 0; Clan? with = null;
            foreach (var (k, worth) in _passes)
            {
                if (Map.Distance(Places[k.Item1].Centre, home) > KnowsWoods && Map.Distance(Places[k.Item2].Centre, home) > KnowsWoods) continue;
                var there = Clans.Find(c => c.Folk && c.Living && RoadOf(c.RoadA, c.RoadB) == k && Map.Distance(c.Camp, home) < KnowsWoods + 3000); int n = there?.Members.Count + there?.With.Count ?? 0;
                // Few are let pass by a band; somebody alone lets most go by. And whoever was hunted there of late is remembered.
                double brings = (there == null || Day - there.CameOn < 20 ? worth * 0.35 / (n + 1) : there.Takes / (n + 1)) * (there != null && Day - there.Hunted < 60 ? 0.5 : 1); if (brings > most) { most = brings; road = k; with = there; }
            }
            if (most * (0.5 + p.Nature.Restless) <= HoldsBack(p, f) || !_rng.Chance(0.25)) continue;
            if (with != null) { if (Takes(with, most)) Joins(p, with, true); } else Takes(p, road);
        }
    }
    /// <summary>A band has room for one more as long as there is something in it for everybody, or they are too few to stop a cart.</summary>
    bool Takes(Clan g, double each) => g.Members.Count < 2 || g.Food > 2 * g.Members.Count && each > 0.35 * Nearest(g.Camp).Market.DaysPay;

    /// <summary>Somebody begins on a road by themselves, if there is a wood to live in beside it and a stretch with nobody near.</summary>
    Clan? Takes(Soul p, (int A, int B) road)
    {
        if (Lurking(road, HomeOf(Families[p.Family]), null) is not { } spot) return null;
        var g = new Clan { Id = Clans.Count, Folk = true, Name = p.Name.Split(' ')[0], Camp = spot.Camp, RoadA = road.A, RoadB = road.B, CameOn = Day, MovedDay = Day, Lurk = new Lair { At = spot.Road, Since = Day } }; Clans.Add(g); Joins(p, g, false); return g;
    }
    /// <summary>Where along a road somebody could wait unseen and live near by: woods, and no village within a good walk.</summary>
    (Point Road, Point Camp)? Lurking((int A, int B) road, Point from, Clan? but)
    {
        var way = Over.Way(Places[road.A].Centre, Places[road.B].Centre); if (way.Path is not { Count: > 1 } path || way.Metres < 2000) return null; (Point, Point)? best = null; double most = double.MinValue;
        for (double at = 800; at < way.Metres - 800; at += 200)
        {
            var spot = TownPlan.Along(path, at); if (Land.Wet(spot) || Places.Exists(s => s.Living && Map.Distance(s.Centre, spot) < 800)) continue;
            for (int k = 0; k < 4; k++)
            {
                double a = 2 * Math.PI * _rng.Unit(), r = 220 + 500 * _rng.Unit(); Point camp = new(spot.X + r * Math.Cos(a), spot.Y + r * Math.Sin(a)); int c = Land.At(camp); if (c < 0 || !Untilled(Land.Kind[c]) || Land.Wet(camp) || Places.Exists(s => s.Living && Map.Distance(s.Centre, camp) < 700) || Clans.Exists(o => o != but && o.Living && Map.Distance(o.Camp, camp) < 500)) continue;
                double good = Math.Min(200, (double)Land.Trees[c]) / 100 + (Land.Kind[c] == Terrain.Forest ? 1.5 : 0) + Math.Min(200, (double)Land.Trees[Math.Max(0, Land.At(spot))]) / 200 - Map.Distance(spot, from) / 3000; if (good > most) { most = good; best = (spot, camp); }
            }
        }
        return best;
    }
    /// <summary>They leave by night with what food they can carry, an axe and a hood.</summary>
    void Joins(Soul p, Clan g, bool others)
    {
        var f = Families[p.Family]; double had = Larder(f); Eaten(f, Math.Min(4, had / Math.Max(1, f.Members.Count))); g.Food += had - Larder(f);
        p.Left = p.Calling; p.Calling = Job.Warrior; p.Gang = g.Id; p.SinceDay = Day; p.Taken = Day; p.Doing = Doing.Rest; p.At = default; g.Members.Add(p.Id); g.Lurk ??= new Lair { At = g.Lurk?.At ?? g.Camp, Since = Day }; TookToTheRoad++;
        Tell("robbers", others ? $"{p.Name} of {Places[f.Place].Name} has gone from home. People say they are with the robbers in the woods." : $"{p.Name} of {Places[f.Place].Name} has gone from home, and nobody will say where.");
    }

    // ---- a band's day ----

    void StepGang(Clan g)
    {
        if (Day % 30 == g.Id % 30) { foreach (var k in g.Fears.Keys.ToArray()) if ((g.Fears[k] *= 0.85) < 0.05) g.Fears.Remove(k); foreach (int k in g.Wary.Keys.ToArray()) if ((g.Wary[k] *= 0.88) < 0.05) g.Wary.Remove(k); }
        g.Takes += 0.05 * (g.Today - g.Takes); g.Today = 0; g.Runner = g.RunsTo = -1; g.With.RemoveAll(w => !_settlers.Contains(w)); if (g.Leader != null && !g.With.Contains(g.Leader)) g.Leader = g.With.FirstOrDefault();
        int n = g.Members.Count; var fit = g.Members.Where(Fit).ToList(); var near = Nearest(g.Camp); double plain = near.Market.Plain, pay = near.Market.DaysPay;
        // One of them minds the camp when there are enough, and whoever is not by the road looks for food.
        var lair = g.Lurk ??= new Lair { At = g.Camp, Since = Day }; lair.Took *= 0.93; lair.Members.Clear(); bool low = Day < g.LowUntil; int stay = low ? fit.Count : fit.Count >= 4 ? 1 + fit.Count / 6 : 0; bool hungry = g.Food < 1.5 * n;
        if (hungry && fit.Count >= 2) stay = Math.Max(stay, fit.Count / 2); if (hungry && fit.Count == 1 && Day % 2 == 0) stay = 1; if (!low && g.Leader == null && _rng.Chance(0.25)) stay = fit.Count;      // nobody lies in the wet every day
        lair.Members.AddRange(fit.OrderBy(i => Own(i, Day, 5)).Skip(stay));
        g.Food += Gleans(g, Math.Min(stay + (hungry ? 1 : 0), fit.Count)) * (Season == 3 ? 0.65 : 1) - n; bool starving = g.Food < 0; if (starving) g.Food = 0; if (g.Food > 20 * n) g.Food -= (g.Food - 20 * n) * 0.04;      // more than they can eat goes off in the damp
        foreach (int i in g.Members.ToArray())
        {
            var p = Souls[i]; p.Health = Math.Clamp(p.Health + (starving ? -0.03 : 0.015), 0, 0.95); bool waits = lair.Members.Contains(i); p.Doing = waits ? Doing.Travel : Doing.Forage; p.AtHome = false; p.At = waits ? Near(lair.At, 12, p.Seed) : Near(g.Camp, 300, p.Seed + Day);
            if (p.Health <= 0 && _rng.Chance(0.2)) { GangLoses(p); if (p.Family >= 0) Die(p, "of hunger, out in the woods"); else p.Alive = false; }
        }
        if (g.Members.Count == 0) return;
        while (g.Huts.Count < (g.Members.Count + 1) / 2 && Poles(g) && PutUpHut(g)) { }
        if (g.Coins > 0 && g.Food < 5 * n) BuysFood(g); if (g.Runner < 0 && Day % 3 == g.Id % 3) Fences(g);
        if (Day % 10 == g.Id % 10) { SharesOut(g, plain); foreach (int i in g.Members.ToArray()) if (Souls[i].Family >= 0) WouldGoHome(Souls[i], g, pay, starving); if (g.Members.Count == 0) return; }
        else if (starving) foreach (int i in g.Members.ToArray()) if (Souls[i].Family >= 0 && _rng.Chance(0.12)) WouldGoHome(Souls[i], g, pay, true);
        if (g.Members.Count == 0) return;
        if (g.Leader == null && Day - g.CameOn > 20 && Day % 10 == g.Id % 10 && (g.Takes / n < 0.2 * pay || Day - g.Hunted < 10)) MovesOn(g);
        // Whoever loses by it calls for the road to be cleared.
        var seat = Places[near.Market.Seat]; if (lair.Members.Count > 0 && lair.Took > 12 && seat.Living && Map.Distance(seat.Centre, lair.At) < 8000 && MusterFor(seat.Id, g.Id, true) == null) Call(seat.Id, g.Id, true, null);
        if (Day % 5 == g.Id % 5) OtherBands(g);
    }

    /// <summary>One of them walks to the nearest village where somebody has food to spare and does not ask, and pays a little over.</summary>
    void BuysFood(Clan g)
    {
        foreach (var s in Places.Where(s => s.Living && Map.Distance(s.Centre, g.Camp) < 7000).OrderBy(s => Map.Distance(s.Centre, g.Camp)))
            foreach (int i in s.Families)
            {
                var f = Families[i]; if (f.Gone || Head(f) is not { } head || head.Nature.Careful > 0.65 || Larder(f) < 12 * Eats(f)) continue;
                int w = 0; for (int k = 1; k <= (int)Ware.Cheese; k++) if (f.Stock[k] * Callings.Feeds[k] > f.Stock[w] * Callings.Feeds[w]) w = k;
                double price = Math.Max(0.01, s.Market.Price[w]) * 1.15, days = Math.Min(8 * g.Members.Count, Larder(f) - 8 * Eats(f)), q = Math.Min(Math.Min(f.Stock[w], days / Callings.Feeds[w]), g.Coins / price); if (q * Callings.Feeds[w] < 1) continue;
                long cost = (long)Math.Ceiling(q * price); cost = Math.Min(cost, g.Coins); g.Coins -= cost; f.Coins += cost; f.Took += cost; f.Stock[w] -= (float)q; g.Food += q * Callings.Feeds[w]; Goes(g, s); return;
            }
    }
    /// <summary>What they have taken is worth nothing in the woods. Somebody in a village gives half of what it would fetch, and asks no questions.</summary>
    void Fences(Clan g)
    {
        foreach (var s in Places.Where(s => s.Living && Map.Distance(s.Centre, g.Camp) < 9000).OrderBy(s => Map.Distance(s.Centre, g.Camp)))
        {
            if (WorthOf(g.Loot, s.Market) < 0.3 * s.Market.DaysPay) return;
            var f = s.Families.Select(i => Families[i]).Where(f => !f.Gone && f.Coins > 0.5 * s.Market.DaysPay && Head(f)!.Nature.Careful < 0.5).OrderByDescending(f => f.Coins * (1 - Head(f)!.Nature.Careful)).FirstOrDefault(); if (f == null) continue;
            long purse = (long)(f.Coins * 0.5), paid = 0; for (int w = 0; w < (int)Ware.Building; w++) { if (g.Loot[w] <= 0.01f) continue; double price = s.Market.Price[w] * 0.5; float n = (float)Math.Min(g.Loot[w], (purse - paid) / Math.Max(0.01, price)); if (n <= 0) continue; g.Loot[w] -= n; f.Stock[w] += n; f.Ask[w] = Math.Max(1, (int)(s.Market.Price[w] * 0.95)); paid += (long)(n * price); }
            if (paid <= 0) continue; f.Coins -= paid; g.Coins += paid; if (_rng.Chance(0.1)) Tell("robbers", $"Somebody in {s.Name} has been buying what is taken on the road."); Goes(g, s); return;
        }
    }
    /// <summary>Whoever goes to a village for them may be known there.</summary>
    void Goes(Clan g, Settlement s)
    {
        if (g.Members.Where(i => Fit(i) && Souls[i].Clan < 0).OrderBy(i => Souls[i].Owes).Select(i => (int?)i).FirstOrDefault() is not { } id) return; var p = Souls[id]; g.Runner = id; g.RunsTo = s.Id; g.Lurk?.Members.Remove(id); p.Doing = Doing.Work; p.At = Near(s.Centre, 25, p.Seed + Day);
        int guards = s.Families.SelectMany(i => Families[i].Members).Count(i => Souls[i].Calling == Job.Guard); if (p.Owes > 0 && _rng.Chance(0.05 * guards * (0.5 + s.Dread))) { Tell("robbers", $"{p.Name} is known in {s.Name}, and the watch has them."); Jails(p, s); }
    }
    /// <summary>What is over when food is seen to goes round, and most of it home.</summary>
    void SharesOut(Clan g, double plain)
    {
        int n = g.Members.Count + g.With.Count; long over = g.Coins - (long)(g.Members.Count * plain * 12), each = over / Math.Max(1, n); if (each <= 0) return;
        foreach (int i in g.Members) if (Souls[i] is { Family: >= 0 } p && !Families[p.Family].Gone) { Families[p.Family].Coins += each; g.Coins -= each; }
        foreach (var w in g.With) { g.Shares[w] = g.Shares.GetValueOrDefault(w) + each; g.Coins -= each; }
    }
    /// <summary>Each of them thinks of home: with enough put by to pay what they owe and live on, or when the woods feed them worse than home would.</summary>
    void WouldGoHome(Soul p, Clan g, double pay, bool starving)
    {
        var f = Families[p.Family]; double enough = p.Owes + pay * (12 + 30 * p.Nature.Restless - 10 * p.Nature.Careful), worse = (starving ? 0.6 : 0) + (g.Takes / g.Members.Count < 0.25 * pay && Day - p.SinceDay > 15 ? 0.35 : 0) + (Day - g.Hunted < 8 ? 0.4 : 0) + 0.4 * p.Nature.Careful - 0.3 * p.Nature.Restless + (p.Spouse >= 0 || f.Members.Count > 1 ? 0.15 : 0);
        if (f.Coins < enough && worse < 0.55) return; if (f.Hunger > 0.4 && starving) return;
        GangLoses(p); CameHome++; var s = Places[f.Place]; p.At = HomeOf(f); long owes = Math.Min(p.Owes, Math.Max(0, f.Coins)); f.Coins -= owes; s.Treasury += owes; p.Owes -= owes;
        Tell("robbers", p.Owes <= 0 && p.Killings == 0 ? $"{p.Name} is home again in {s.Name}{(owes > 0 ? $", and has paid {owes:N0} coins for what they took" : "")}." : $"{p.Name} has come home to {s.Name}, and cannot pay for what they took.");
        if (p.Owes > 0 || p.Killings > 0) { int guards = s.Market.Hands[(int)Job.Guard]; if (_rng.Chance(1 - 0.7 * Math.Pow(0.6, guards))) Jails(p, s); }
    }
    /// <summary>One fewer of them. A band with nobody left leaves what it had where it lies.</summary>
    void GangLoses(Soul p)
    {
        if (p.Gang < 0) return; var g = Clans[p.Gang]; g.Members.Remove(p.Id); g.Lurk?.Members.Remove(p.Id); p.Gang = -1; if (g.Runner == p.Id) g.Runner = -1; if (p.Clan < 0) { p.Calling = p.Left == Job.Warrior ? Job.None : p.Left; p.SinceDay = Day; p.ThinkDay = Day + 1; }
        if (g.Members.Count > 0) return; foreach (var w in g.With.ToArray()) { CollectShare(g, w); w.Pay(g.Coins / g.With.Count); } if (g.With.Count > 0) { g.Coins %= g.With.Count; g.With.Clear(); g.Leader = null; } Ends(g, p);
    }
    void Ends(Clan g, Soul? last)
    {
        // The last to go takes what coin and food there is.
        g.Lurk = null; g.Huts.Clear(); if (last is { Alive: true, Family: >= 0 } && !Families[last.Family].Gone) { var f = Families[last.Family]; f.Coins += g.Coins; for (int w = 0; w < Callings.Wares; w++) f.Stock[w] += g.Loot[w]; f.Stock[0] += (float)(g.Food / Callings.Feeds[0]); } else Nearest(g.Camp).Treasury += g.Coins;
        g.Coins = 0; g.Food = 0; Array.Clear(g.Loot); if (g.Folk) Tell("robbers", $"There is nobody left at {g.Name}'s camp in the woods.");
    }
    /// <summary>The road is not worth it, or it has grown too hot for them. They try another that is.</summary>
    void MovesOn(Clan g)
    {
        var now = RoadOf(g.RoadA, g.RoadB); double here = _passes.GetValueOrDefault(now) * (Day - g.Hunted < 10 ? 0.4 : 1), most = here * 1.2; (int, int)? to = null;
        foreach (var (k, worth) in _passes) if (k != now && worth > most && (Map.Distance(Places[k.Item1].Centre, g.Camp) < 2 * KnowsWoods || Map.Distance(Places[k.Item2].Centre, g.Camp) < 2 * KnowsWoods) && !Clans.Exists(c => c != g && c.Folk && c.Living && RoadOf(c.RoadA, c.RoadB) == k)) { most = worth; to = k; }
        if (Lurking(to ?? now, g.Camp, g) is { } spot) Settles(g, to ?? now, spot);
    }
    void Settles(Clan g, (int A, int B) road, (Point Road, Point Camp) spot) { (g.RoadA, g.RoadB) = road; g.Camp = spot.Camp; g.Huts.Clear(); g.Poles = 0; g.CameOn = g.MovedDay = Day; g.Lurk = new Lair { At = spot.Road, Since = Day }; Tell("robbers", $"{g.Name}'s robbers have been seen on the road between {Places[road.A].Name} and {Places[road.B].Name}."); }

    // ---- what happens on the road ----

    /// <summary>
    /// Robbers have seen somebody coming. They let go by whoever they do not expect to beat. Whoever is stopped gives up what is asked, or
    /// does not, by what they are like and by who is with them.
    /// </summary>
    /// <returns>Null if nobody stepped out.</returns>
    HoldupEnd? Stops(Clan g, Soul victim, IReadOnlyList<int> beside, double along, Point at, out bool killed, double more = 0)
    {
        killed = false; var band = g.Lurk!.Members.Where(i => Fit(i)).ToList(); int with = g.With.Count(w => w.Stood is { } p && w.StoodOn >= Day - 1 && Map.Distance(p, g.Lurk.At) < 200); if (band.Count + with == 0 || Families[victim.Family].Members.Exists(i => Souls[i].Gang == g.Id)) return null;
        double ours = band.Sum(i => Strength(Souls[i])) + with, theirs = more + Strength(victim) + beside.Sum(i => _escorts.ContainsKey(i) ? GuardStrength * (0.7 + 0.3 * Souls[i].Health) : Strength(Souls[i])), odds = ours * ours / (ours * ours + theirs * theirs), bold = band.Count == 0 ? 0.5 : band.Average(i => Souls[i].Nature.Restless);
        if (odds < 0.62 - 0.3 * bold) return null;
        bool gives = _rng.Chance(Math.Clamp(0.3 + 0.6 * victim.Nature.Careful + 0.8 * (odds - 0.6), 0.05, 0.97)); var end = gives ? HoldupEnd.Yields : _rng.Chance(odds) ? HoldupEnd.Robbed : HoldupEnd.BeatsThemOff;
        if (!gives)
        {
            // It comes to blows. Whoever has the worse of it is hurt, and now and then somebody dies.
            var hurt = end == HoldupEnd.Robbed ? victim : band.Count > 0 ? Souls[band[_rng.Next(band.Count)]] : null;
            if (hurt != null) { hurt.Health = Math.Min(hurt.Health, 0.45); killed = _rng.Chance(end == HoldupEnd.Robbed ? 0.12 * (1.4 - Families[victim.Family].Hunger) : 0.2) && !hurt.Played; if (killed) { hurt.FellDay = Day; if (hurt == victim) { if (band.Count > 0) Souls[band[_rng.Next(band.Count)]].Killings++; } else { GangLoses(hurt); if (hurt.Family >= 0) Die(hurt, "robbing on the road"); else hurt.Alive = false; } } }
        }
        // Whoever is played and lay in wait with them did it as much as they did, and was seen.
        if (end != HoldupEnd.BeatsThemOff && with > 0) foreach (var w in g.With) if (w.Stood is { } p && w.StoodOn >= Day - 1 && Map.Distance(p, g.Lurk.At) < 200) Wronged(CrimeKind.Robbery, w, victim.Id, 0, 0, 0, new List<int> { victim.Id });
        _holdups.Add(new Holdup(Day, g.Id, victim.Id, along, at, band, beside, end, killed)); if (end == HoldupEnd.BeatsThemOff) { var s = Places[Families[victim.Family].Place]; g.Wary[s.Id] = Math.Min(1, g.Wary.GetValueOrDefault(s.Id) + 0.1); Tell("robbery", $"{victim.Name} of {s.Name} is set upon by robbers on the road and beats them off."); }
        return end;
    }
    /// <summary>What was taken is counted against each who took it, and against the road.</summary>
    void TookFrom(Clan g, Settlement home, double worth, int from, int to, double fear)
    {
        g.Today += worth; if (g.Lurk != null) { g.Lurk.Took += worth / 40.0 + 6; int n = Math.Max(1, g.Lurk.Members.Count); foreach (int i in g.Lurk.Members) Souls[i].Owes += (long)Math.Ceiling(worth / n); } home.Robbed += worth * 0.03; Places[to].Robbed += worth * 0.01; var k = RoadOf(from, to); _peril[k] = Math.Min(0.95, _peril.GetValueOrDefault(k) + fear); Alarm(home, fear * 0.05);
        // After that they keep off the road until the talk has died down, and the longer the better they live just now.
        double plenty = Math.Min(1, g.Food / (12.0 * Math.Max(1, g.Members.Count))) * Math.Min(1, g.Coins / (4 * home.Market.DaysPay * Math.Max(1, g.Members.Count))); g.LowUntil = Day + 2 + _rng.Next(4) + (int)(8 * plenty);
    }
    /// <summary>A cart meets a band. True if that is all it meets today.</summary>
    bool CartStopped(Clan g, Family f, Journey t, double hit)
    {
        var p = Souls[t.Who]; if (Stops(g, p, t.Guards, hit, TownPlan.Along(t.Path, hit), out bool dead, 1.1 * t.Sworn.Count(w => ByTheCart(w, t))) is not { } end) return false; if (end == HoldupEnd.BeatsThemOff) return true;
        double part = end == HoldupEnd.Yields ? Handed : ByForce, food = 0, worth = 0; var m = Places[t.To].Market;
        for (int w = 0; w < Callings.Wares; w++) { float n = (float)(t.Cargo[w] * part); if (n <= 0) continue; t.Cargo[w] -= n; if (w < (int)Ware.Building) worth += n * m.Price[w]; if (Callings.Food((Ware)w)) food += n * Callings.Feeds[w]; else g.Loot[w] += n; }
        long purse = (long)(Math.Max(0, f.Coins) * (end == HoldupEnd.Yields ? PurseHanded : PurseBeaten)); f.Coins -= purse; g.Coins += purse; g.Food += food; TookFrom(g, Places[f.Place], worth + purse, t.From, t.To, end == HoldupEnd.Yields ? 0.2 : 0.4);
        Tell("robbery", $"{p.Name} of {Places[f.Place].Name} {(end == HoldupEnd.Yields ? "hands robbers what they ask for on the road" : "is beaten and robbed on the road")}."); if (dead) Die(p, "at the hands of robbers"); return true;
    }
    /// <summary>Somebody on foot meets a band: what they have on them is their purse and their bundle.</summary>
    bool WalkerStopped(Clan g, Wayfarer w, Family f, double hit)
    {
        var p = Souls[w.Who]; var others = _wayfarers.Where(o => o != w && o.Path != null && o.Homeward == w.Homeward && o.To == w.To && Math.Abs(o.Gone - w.Gone) < 400).Select(o => o.Who).ToList(); if (Stops(g, p, others, hit, TownPlan.Along(w.Path!, hit), out bool dead) is not { } end) return false; if (end == HoldupEnd.BeatsThemOff) return true;
        double part = end == HoldupEnd.Yields ? 0.5 : 1, worth = 0; var m = Places[f.Place].Market; for (int k = 0; k < (int)Ware.Building; k++) { float n = (float)(w.Bag[k] * part); if (n <= 0) continue; w.Bag[k] -= n; worth += n * m.Price[k]; if (Callings.Food((Ware)k)) g.Food += n * Callings.Feeds[k]; else g.Loot[k] += n; }
        long purse = (long)(Math.Max(0, f.Coins) * (end == HoldupEnd.Yields ? 0.08 : 0.15)); f.Coins -= purse; g.Coins += purse; TookFrom(g, Places[f.Place], worth + purse, StandsIn(w), BoundFor(w), end == HoldupEnd.Yields ? 0.12 : 0.25);
        Tell("robbery", $"{p.Name} of {Places[f.Place].Name} {(end == HoldupEnd.Yields ? "gives robbers their purse on the road" : "is beaten and robbed on the road")}."); if (dead) Die(p, "at the hands of robbers"); return true;
    }
    /// <summary>What a coach meets, and who in it counts against stopping it: everybody grown.</summary>
    bool CoachStopped(Clan g, Coach c, Family f, double hit)
    {
        var them = c.Aboard.Where(i => Souls[i] is { Alive: true } p && p.Years(Day) >= 16).ToList(); if (Stops(g, Souls[c.Driver], them, hit, TownPlan.Along(c.Path!, hit), out bool dead) is not { } end) return false; if (end == HoldupEnd.BeatsThemOff) return true;
        double part = end == HoldupEnd.Yields ? 0.06 : 0.14; long purse = 0; foreach (int i in them.Append(c.Driver)) { var home = i == c.Driver ? f : Families[Souls[i].Family]; long n = (long)(Math.Max(0, home.Coins) * part); home.Coins -= n; purse += n; } g.Coins += purse; long goods = LoadsRobbed(c, g, end == HoldupEnd.Yields ? Handed : ByForce);
        TookFrom(g, Places[c.At], purse + goods, c.At, c.To, end == HoldupEnd.Yields ? 0.3 : 0.45); Tell("robbery", $"Robbers stop the coach from {Places[c.At].Name} to {Places[c.To].Name} and take {purse:N0} coins{(goods > 0 ? $" and {goods:N0} coins' worth of parcels" : "")}."); if (dead) Die(Souls[c.Driver], "at the hands of robbers"); return true;
    }

    // ---- those who go with a cart ----

    readonly Dictionary<int, int> _escorts = new();
    /// <summary>The household whose cart somebody is walking beside today for pay, or null.</summary>
    public Family? EscortOf(int soul) => _escorts.TryGetValue(soul, out int f) ? Families[f] : null;
    public int GuardsHired;
    /// <summary>Whoever is hired is about the cart until it is home again.</summary>
    void EscortsDay()
    {
        _escorts.Clear();
        foreach (var f in Families) if (f.Trip is { Guards.Count: > 0 } t) { t.Guards.RemoveAll(i => !Souls[i].Alive || Away(Souls[i])); foreach (int i in t.Guards) { var p = Souls[i]; _escorts[i] = f.Id; p.Taken = Day; p.ThinkDay = Math.Max(p.ThinkDay, Day + 1); p.Doing = Doing.Travel; p.Acting = Job.Guard; p.AtHome = false; p.For = -1; p.At = TownPlan.Along(t.Path, t.Gone); } }
    }
    /// <summary>
    /// Before a cart sets out whoever drives it weighs what the road has lately taken from others against what somebody asks to walk beside it.
    /// They hire one more as long as one more saves more than they cost. Those hired are people of the village, and their own work waits.
    /// </summary>
    void HiresGuards(Family f, Journey t)
    {
        double peril = Peril(t.From, t.To); if (peril < 0.05) return; var s = Places[f.Place]; double carries = WorthOf(t.Cargo, Places[t.To].Market) + WorthOf(t.Means, Places[t.To].Market), loses = Math.Min(1, 1.5 * peril) * (0.5 * carries + 0.14 * Math.Max(0, f.Coins)), days = 3 + 2 * Math.Ceiling(t.Metres / RoadDay(f));
        foreach (var p in Able(s).Where(p => p.Family != f.Id && CouldGo(p) && p.Nature.Careful < 0.7).OrderBy(Asks).Take(6).ToList())
        {
            long asks = (long)Math.Ceiling(Asks(p) * (0.8 + 0.6 * peril + 0.4 * p.Nature.Careful)); double saves = loses * 0.55; if (saves < asks * days || f.Coins < asks * days * 1.5) return;
            t.Guards.Add(p.Id); t.GuardPay = Math.Max(t.GuardPay, asks); loses -= saves; GuardsHired++; Tell("guard", $"{p.Name} of {s.Name} is hired to go with {Souls[t.Who].Name}'s cart to {Places[t.To].Name}, for {asks} coins a day.");
        }
    }
    void PaysGuards(Family f, Journey t)
    {
        PaysSworn(f, t); foreach (int i in t.Guards.ToArray()) { if (f.Coins < t.GuardPay) { t.Guards.Remove(i); continue; } var g = Families[Souls[i].Family]; f.Coins -= t.GuardPay; g.Coins += t.GuardPay; g.Took += t.GuardPay; Learn(Souls[i], Job.Guard); }
    }

    // ---- other bands ----

    /// <summary>Two bands on one stretch of road: they keep clear, fight, pay, come to terms, or become one.</summary>
    void OtherBands(Clan g)
    {
        foreach (var o in Clans.ToArray())
        {
            if (o == g || !o.Living || !g.Living || o.Lurk is not { Members.Count: > 0 } there || g.Lurk is not { Members.Count: > 0 } here || Map.Distance(there.At, here.At) > 2500 && Map.Distance(o.Camp, g.Camp) > 2500 || g.Peace.GetValueOrDefault(o.Id) > Day || o.Peace.GetValueOrDefault(g.Id) > Day) continue;
            double ours = here.Members.Sum(i => Strength(Souls[i])), theirs = there.Members.Sum(i => Strength(Souls[i])), odds = ours * ours / (ours * ours + theirs * theirs); var (strong, weak) = ours >= theirs ? (g, o) : (o, g); double edge = Math.Max(odds, 1 - odds); bool blood = g.Peace.GetValueOrDefault(o.Id) < 0;
            // A few hungry people beside a strong band would sooner be of it. People among trolls are taken for what they can carry and who they know.
            if (!blood && weak.Folk && weak.With.Count == 0 && edge > 0.7 && weak.Members.Count <= 3 && (weak.Food < 3 * weak.Members.Count || weak.Takes < strong.Takes) && _rng.Chance(0.4)) { Absorbs(strong, weak); return; }
            if (edge > (blood ? 0.6 : 0.78) && _rng.Chance(0.5)) { Clash(strong, weak); return; }
            if (edge > 0.65 && weak.Coins > 200) { long pays = weak.Coins / 4; weak.Coins -= pays; strong.Coins += pays; g.Peace[o.Id] = o.Peace[g.Id] = Day + 40; Tell("robbers", $"{weak.Name}'s {They(weak)} pay {strong.Name}'s {They(strong)} to be left alone."); return; }
            // As strong as each other, both would lose by it: they share the road, and stop together what neither could alone.
            g.Peace[o.Id] = o.Peace[g.Id] = Day + 60; if (!blood) Tell("robbers", $"{g.Name}'s {They(g)} and {o.Name}'s {They(o)} have come to terms over the road near {Nearest(here.At).Name}."); return;
        }
    }
    void Absorbs(Clan into, Clan g)
    {
        foreach (int i in g.Members.ToList()) { var p = Souls[i]; into.Members.Add(i); if (p.Clan >= 0) p.Clan = into.Id; else p.Gang = into.Id; } into.Food += g.Food; into.Coins += g.Coins; for (int w = 0; w < Callings.Wares; w++) into.Loot[w] += g.Loot[w];
        // Whoever is played and was with them goes along to other people; trolls have no use for them.
        foreach (var w in g.With) if (into.Folk) { into.With.Add(w); into.Shares[w] = into.Shares.GetValueOrDefault(w) + g.Shares.GetValueOrDefault(w); } else CollectShare(g, w); g.With.Clear(); g.Shares.Clear(); g.Leader = null;
        int n = g.Members.Count; g.Members.Clear(); g.Lurk = null; g.Huts.Clear(); g.Food = 0; g.Coins = 0; Array.Clear(g.Loot); Tell("robbers", $"{(n == 1 ? $"{g.Name} the robber has" : $"{g.Name}'s {n} robbers have")} gone over to {into.Name}'s {They(into)}.");
    }
    void Clash(Clan strong, Clan weak)
    {
        var a = strong.Lurk!; var b = weak.Lurk!; var fallen = new List<int>(); var x = new Fight(Day, 11, b.At, Math.Atan2(a.At.Y - b.At.Y, a.At.X - b.At.X), strong.Id, Nearest(b.At).Id, a.Members.ToArray(), b.Members.ToArray(), fallen); Fights.Add(x);
        var ours = a.Members.Select(i => Souls[i]).ToList(); var theirs = b.Members.Select(i => Souls[i]).ToList(); bool won = Blows(ours, theirs, 1, fallen, ours.Count * 2 / 3); x.TrollsWon = won; BuryBand(fallen, "in a fight between robbers");
        strong.Peace[weak.Id] = weak.Peace[strong.Id] = -1; var loser = won ? weak : strong; Tell("battle", $"{strong.Name}'s {They(strong)} and {weak.Name}'s {They(weak)} fight over the road near {Nearest(b.At).Name}. {(fallen.Count == 0 ? "Nobody dies of it" : $"{fallen.Count} lie dead")}, and {loser.Name}'s have to go.", 12);
        if (!loser.Living) return; if (loser.Folk) { loser.Hunted = Day; MovesOn(loser); } else { loser.Lurk = null; loser.StruckDay = Day; }
    }
    /// <summary>The dead of a band, people and trolls alike.</summary>
    void BuryBand(List<int> fallen, string how) { foreach (int i in fallen) { var p = Souls[i]; if (!p.Alive) continue; p.FellDay = Day; if (p.Gang >= 0) GangLoses(p); if (p.Clan >= 0) TrollDies(p); else { Killed++; Die(p, how); } } }

    /// <summary>A village has beaten a band. Whoever was knocked down is taken; of those on their feet the quick get away.</summary>
    int Rounds(Clan g, Settlement s, IReadOnlyList<int> were, List<Soul> up)
    {
        int taken = 0; g.Hunted = Day; foreach (int i in were) { var p = Souls[i]; if (!p.Alive || p.Gang < 0 || p.Clan >= 0) continue; if (up.Contains(p) && _rng.Chance(0.75)) continue; Jails(p, s); taken++; } return taken;
    }

    // ---- held ----

    /// <summary>What a day held works off, as a part of a day's pay; the fewest and the most days; and how long for whoever has killed and is let live.</summary>
    const double WorksOff = 0.5; const int LeastHeld = 8, MostHeld = 60, HeldForKilling = 2 * World.DaysPerYear;
    /// <summary>How far a place takes prisoners to where there is a jail.</summary>
    const double TakesThem = 14_000;
    /// <summary>The jail of a place, once it is built, or null.</summary>
    public Structure? JailOf(Settlement s) => s.Works.Find(w => w.Plan == "jail" && w.Done);
    public int Jailed, Hanged, BrokeOut;
    /// <summary>Somebody taken for robbery is brought to the nearest jail, or held bound on the square of the place that has them until it has one.</summary>
    void Jails(Soul p, Settlement by, string reason = "robbery")
    {
        if (p.Gang >= 0) GangLoses(p); var to = Places.Where(s => s.Living && Map.Distance(s.Centre, by.Centre) < TakesThem && JailOf(s) != null).OrderBy(s => Map.Distance(s.Centre, by.Centre)).FirstOrDefault() ?? by; var f = Families[p.Family];
        long paid = Math.Min(p.Owes, Math.Max(0, f.Coins) / 2); f.Coins -= paid; by.Treasury += paid; p.Owes -= paid; p.Jail = to.Id; p.JailedOn = Day; _held.Add(p.Id); p.Taken = Day; Jailed++;
        int days = Math.Clamp(LeastHeld + (int)(p.Owes / (WorksOff * by.Market.DaysPay)), LeastHeld, MostHeld); p.FreeOn = Day + days; p.HeardOn = p.Killings > 0 || p.Owes > 10 * by.Market.DaysPay ? Day + 3 : -1;
        Tell("jail", $"{p.Name} of {Places[f.Place].Name} is taken for {reason} and held in {to.Name}{(p.HeardOn > 0 ? ", to be heard" : $" for {days} days")}.");
    }
    void JailDay()
    {
        foreach (int id in _held.ToArray())
        {
            var p = Souls[id]; if (p.Jail < 0 || !p.Alive) { p.Jail = -1; _held.Remove(id); continue; } var s = Places[p.Jail]; p.Taken = Day; p.ThinkDay = Day + 5; p.Doing = Doing.Rest; p.Acting = Job.None; p.AtHome = false; p.For = -1; p.At = JailOf(s)?.Place.At ?? s.Centre;
            if (!s.Living) { Freed(p, "there is nobody left to hold them"); continue; }
            // They have to be fed, and it is the place that pays.
            if (s.Families.Select(i => Families[i]).Where(f => !f.Gone && Larder(f) > 4 * Eats(f)).OrderByDescending(Larder).FirstOrDefault() is { } cook && s.Treasury >= (long)Math.Ceiling(s.Market.Plain)) { long cost = (long)Math.Ceiling(s.Market.Plain); s.Treasury -= cost; cook.Coins += cost; cook.Took += cost; Eaten(cook, 1); p.Health = Math.Min(0.9, p.Health + 0.01); }
            else { p.Health = Math.Max(0.2, p.Health - 0.02); p.FreeOn -= 2; }
            if (p.HeardOn == Day) { Heard(p, s); if (!p.Alive) continue; }
            if (Day >= p.FreeOn && p.HeardOn < Day) Freed(p, null);
        }
        foreach (var g in Clans) if (g.Folk && g.Living) BreaksOut(g);
    }
    /// <summary>The place hears a killing or a great robbery. Only a proven killer can die for it, and only where people are afraid and angry enough.</summary>
    void Heard(Soul p, Settlement s)
    {
        if (p.Killings > 0)
        {
            double mood = s.Dread + 0.2 * p.Killings + 0.2 * Math.Min(1, s.Robbed / Math.Max(1, s.Market.DaysPay)) - (Families[p.Family].Place == s.Id ? 0.15 : 0);
            if (_rng.Chance(Math.Clamp(mood, 0, 0.9))) { Hanged++; p.FellDay = Day; p.Jail = -1; RaisesGallows(s); _dooms.Add((Day, p.Id, s.Id)); Tell("jail", $"{s.Name} hears {p.Name}, finds that they killed on the road, and puts them to death.", 12); Die(p, "for killing on the road"); return; }
            p.FreeOn = Day + HeldForKilling; Tell("jail", $"{s.Name} hears {p.Name}, finds that they killed on the road, and holds them for {HeldForKilling} days.", 12); return;
        }
        Tell("jail", $"{s.Name} hears {p.Name} for what they took on the road, and holds them for {Math.Max(1, p.FreeOn - Day)} days more.", 12);
    }
    /// <summary>What a gallows takes in planks, bought by the place from whoever has them.</summary>
    const int GallowsTakes = 10;
    /// <summary>The first time a place puts somebody to death it has a gallows made on open ground by the square, and that stands from then on. Where there are no planks or no money for them it is done without.</summary>
    void RaisesGallows(Settlement s)
    {
        if (s.GallowsDay > 0 || Puts(s, GallowsTakes, 94) is not { } spot) return; (s.GallowsAt, s.GallowsFacing) = spot; s.GallowsDay = Day; Tell("jail", $"{s.Name} puts up a gallows by the square.", 12);
    }
    /// <summary>Finds open ground by the square for something of the place's own, and buys the planks for it from whoever has them. Null, and nothing bought, where there is no room, no planks or no money.</summary>
    (Point At, double Facing)? Puts(Settlement s, int planks, int roll)
    {
        long price = (long)Math.Ceiling(s.Market.Price[(int)Ware.Plank]); var from = s.Families.Select(i => Families[i]).Where(f => !f.Gone && f.Stock[(int)Ware.Plank] >= 1).OrderByDescending(f => f.Stock[(int)Ware.Plank]).ToList();
        if (from.Sum(f => (int)f.Stock[(int)Ware.Plank]) < planks || s.Treasury < price * planks) return null;
        for (int k = 0; k < 60; k++)
        {
            double turn = 2 * Math.PI * Own(s.Id, k, roll), far = 5 + 0.35 * k; var at = new Point(s.Centre.X + far * Math.Cos(turn), s.Centre.Y + far * Math.Sin(turn)); double facing = turn + Math.PI, c = Math.Cos(facing), z = Math.Sin(facing);
            bool open = s.Works.TrueForAll(w => Map.Distance(w.Place.At, at) > 4) && !(s.GallowsDay > 0 && Map.Distance(s.GallowsAt, at) < 5) && !(s.ChestDay > 0 && Map.Distance(s.ChestAt, at) < 5); for (int x = -1; x <= 2 && open; x++) for (int y = -1; y <= 1 && open; y++) { var q = new Point(at.X + 1.2 * x * c - 1.5 * y * z, at.Y + 1.2 * x * z + 1.5 * y * c); open = s.Streets.Open(q) && !Land.Wet(q); }
            if (!open) continue;
            foreach (var f in from) { int n = Math.Min(planks, (int)f.Stock[(int)Ware.Plank]); if (n == 0) break; f.Stock[(int)Ware.Plank] -= n; f.Coins += n * price; f.Took += n * price; s.Treasury -= n * price; planks -= n; }
            return (at, facing);
        }
        return null;
    }
    /// <summary>Who was put to death on a square, and when.</summary>
    readonly List<(int Day, int Who, int Place)> _dooms = new(); public IReadOnlyList<(int Day, int Who, int Place)> Dooms => _dooms;
    void Freed(Soul p, string? why)
    {
        var f = Families[p.Family]; var s = Places[p.Jail]; p.Jail = -1; p.HeardOn = -1; p.Owes = 0; p.Killings = 0; p.Thief++; p.ThinkDay = Day; p.At = HomeOf(f); Tell("jail", $"{p.Name} is let out in {s.Name}{(why == null ? "" : $": {why}")}, and goes home to {Places[f.Place].Name}.");
    }
    /// <summary>A band that is stronger than the watch may come for one of its own.</summary>
    void BreaksOut(Clan g)
    {
        if (Day % 4 != g.Id % 4) return; if (_held.Count == 0) return; var there = _held.Select(i => Souls[i]).Where(p => p.Jail >= 0 && p.Alive && p.SinceDay > Day - 80 && Map.Distance(Places[p.Jail].Centre, g.Camp) < 9000).ToList(); if (there.Count == 0) return; var s = Places[there[0].Jail]; var band = g.Members.Where(Fit).ToList();
        double watch = s.Families.SelectMany(i => Families[i].Members).Where(i => Souls[i].Calling == Job.Guard).Sum(i => Strength(Souls[i])) + (JailOf(s) != null ? 2.5 : 0.8), ours = band.Sum(i => Strength(Souls[i])); if (ours < 1.3 * watch || !_rng.Chance(0.12 * (1 + band.Average(i => Souls[i].Nature.Restless)))) return;
        foreach (var p in there.Where(p => p.Jail == s.Id)) { p.Jail = -1; p.HeardOn = -1; p.Left = p.Calling; p.Calling = Job.Warrior; p.Gang = g.Id; g.Members.Add(p.Id); BrokeOut++; } Alarm(s, 0.2); Tell("jail", $"{g.Name}'s robbers come to {s.Name} by night and break out {(there.Count == 1 ? there[0].Name : $"{there.Count} of their own")}.", 2);
    }
}
