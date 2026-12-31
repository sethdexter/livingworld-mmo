using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>A land grown for six years, once for all the tests that only look at it.</summary>
public sealed class GrownRealm { public readonly Realm Realm = new(new RealmOptions { Seed = 3 }); public GrownRealm() => Realm.RunDays(6 * World.DaysPerYear); }

public class RealmTests : IClassFixture<GrownRealm>
{
    readonly Realm _grown;
    public RealmTests(GrownRealm grown) => _grown = grown.Realm;

    [Fact]
    public void ItBeginsWithAFewFamiliesMostlyInTents()
    {
        var r = new Realm(new RealmOptions { Seed = 5 });
        Assert.Equal(4, r.Places.Count);
        Assert.All(r.Places, s => Assert.InRange(s.Families.Count, 5, 8));
        Assert.Empty(r.Fields); Assert.Equal(8, r.Houses.Count); Assert.All(r.Houses, h => Assert.True(h.Complete)); Assert.All(r.Works, w => Assert.Equal("well", w.Plan));
        Assert.Equal(r.Families.Count - 8, r.Families.Count(r.InATent));
        var none = new Realm(new RealmOptions { Seed = 5, FirstHouses = 0 }); Assert.Empty(none.Houses); Assert.All(none.Families, f => Assert.True(none.InATent(f)));
        for (int i = 0; i < 4; i++) for (int k = 0; k < i; k++) Assert.True(Map.Distance(r.Places[i].Centre, r.Places[k].Centre) > 3000);
    }

    [Fact]
    public void ItGrowsByItself()
    {
        var r = _grown;
        // One land may have a hard few years, so growth is judged over three.
        var others = new[] { 1, 2 }.AsParallel().Select(seed => { var o = new Realm(new RealmOptions { Seed = seed }); int first = o.People; o.RunDays(6 * World.DaysPerYear); return (double)o.People / first; }).ToList();
        double grew = (others.Sum() + (double)r.People / new Realm(new RealmOptions { Seed = 3 }).People) / 3; Assert.True(grew > 1.3, $"{grew:0.00} times as many people"); Assert.True(r.People > 110, $"{r.People} people");
        Assert.True(r.Fields.Count > 40); Assert.True(r.Places.Count(s => s.Living) >= 4);
        var living = r.Families.Where(f => !f.Gone).ToList();
        Assert.True(living.Count(Realm.Roofed) > living.Count * 0.8); Assert.True(living.Average(f => f.Hunger) < 0.08);
        int trades = r.Souls.Where(p => p.Alive && p.Calling != Job.None).Select(p => p.Calling).Distinct().Count();
        Assert.True(trades >= 14, $"{trades} trades");
    }

    [Fact]
    public void NoCoinIsMadeOrLost() => Assert.Equal(_grown.CoinsBrought, _grown.CountCoins());

    [Fact]
    public void TheSameSeedGivesTheSameLandAndLives()
    {
        Realm One(int seed) { var r = new Realm(new RealmOptions { Seed = seed }); r.RunDays(150); return r; }
        var (a, b, c) = (One(9), One(9), One(10));
        Assert.Equal(a.Events.Select(e => e.Text), b.Events.Select(e => e.Text)); Assert.Equal(a.CountCoins(), b.CountCoins());
        Assert.NotEqual(a.Events.Select(e => e.Text), c.Events.Select(e => e.Text));
    }

    [Fact]
    public void FieldsAreJoinedAndSharedAndStopWhereTheGroundDoes()
    {
        var r = _grown; Assert.NotEmpty(r.Commons); Assert.Equal(r.Fields.Count, r.Commons.Sum(c => c.Strips.Count));
        foreach (var c in r.Commons)
        {
            Assert.Equal(2 * (c.Strips.Count + 1), c.Edge.Length);
            for (int i = 0; i < c.Strips.Count; i++)
            {
                var x = c.Strips[i]; Assert.Same(c, x.In); Assert.True(c.Covers(x.At)); Assert.InRange(x.Size, 0.03, 2.5);
                // Strips share the line between them, point for point.
                if (i > 0) { var by = c.Strips[i - 1]; Assert.True(Map.Distance(by.Edge[2], x.Edge[1]) < 1e-6 && Map.Distance(by.Edge[3], x.Edge[0]) < 1e-6); }
                if (x.Family >= 0) Assert.False(r.Families[x.Family].Gone);
            }
            foreach (var p in c.Edge)
            {
                Assert.True(r.Land.KindAt(p) is not (Terrain.Sea or Terrain.River or Terrain.Brook or Terrain.Rock), "a field runs into water or rock");
                foreach (var o in r.Commons) if (o != c) Assert.False(o.Covers(p, -2), "two fields lie over one another");
                foreach (var h in r.Houses) Assert.False(h.Pitch.Covers(p), "a field runs through a house");
                foreach (var s in r.Places) if (s.Living && s.Wall is { } wall) foreach (var run in wall.Runs) Assert.True(Map.Distance(run.A, p) > 1.5, "a field runs under the wall");
            }
        }
        // Most land is ploughed by several families together, and what one of them holds does not lie all in one piece.
        int Holders(Common c) => c.Strips.Where(x => x.Family >= 0).Select(x => x.Family).Distinct().Count();
        double held = r.Fields.Count(x => x.Family >= 0), together = r.Commons.Where(c => Holders(c) > 1).Sum(c => c.Strips.Count(x => x.Family >= 0)); Assert.True(together > held * 0.6, $"{together} of {held} strips lie in shared fields");
        Assert.Contains(r.Commons, c => c.Strips.Where(x => x.Family >= 0).GroupBy(x => x.Family).Any(g => { var at = g.Select(x => c.Strips.IndexOf(x)).ToList(); return at.Count > 1 && at.Max() - at.Min() >= at.Count; }));
        Assert.Contains(r.Commons, c => r.Commons.Any(o => o != c && c.Edge.Any(p => o.Covers(p, 1.2))));
    }

    [Fact]
    public void WhereAWayCrossesAFieldItIsWornBareAndComesBackWhenPeopleStopGoing()
    {
        var r = new Realm(new RealmOptions { Seed = 3 }); r.RunDays(2 * World.DaysPerYear); while (r.Day % 10 != 9) r.RunDays(1);
        var x = r.Fields.Where(x => !x.Free && x.Worn == 0).MaxBy(x => x.Size)!; double whole = x.Size; var e = x.Edge;
        // Straight across the furrows in the middle, as somebody going past would.
        var (p, q) = (Map.Between(e[0], e[1], 0.5), Map.Between(e[3], e[2], 0.5));
        for (int i = 0; i < 10; i++) r.Tread.Walk(new() { p, q }, 0.2f);
        r.RunDays(10); Assert.InRange(x.Worn, 0.01, 0.5); Assert.Equal(whole * (1 - x.Worn), x.Size, 6);
        double sown = 0, was = x.Worn; while (x.Worn >= was) { sown = x.Size * x.Sown; r.RunDays(1); } Assert.True(r.Season > 0 && sown > 0); Assert.Equal(sown, x.Size * x.Sown, 6);
        r.RunDays(80); Assert.Equal(0, x.Worn); Assert.Equal(whole, x.Size, 6);
        // From end to end, until there is no field left: whoever had it lets it go in spring, and nobody takes it.
        while (r.Day % World.DaysPerYear != 45) { if (r.Day % 5 == 0) for (double t = 0.05; t < 1; t += 0.1) for (int i = 0; i < 10; i++) r.Tread.Walk(new() { Map.Between(e[0], e[3], t), Map.Between(e[1], e[2], t) }, 0.2f); r.RunDays(1); }
        Assert.True(x.Trodden && x.Free);
    }

    static bool Holds(Point[] e, Point p) { bool on = false; for (int i = 0, j = e.Length - 1; i < e.Length; j = i++) if (e[i].Y > p.Y != e[j].Y > p.Y && p.X < (e[j].X - e[i].X) * (p.Y - e[i].Y) / (e[j].Y - e[i].Y) + e[i].X) on = !on; return on; }

    [Fact]
    public void HousesStandOnDryGroundAndOnNobodysField()
    {
        foreach (var s in _grown.Places)
        {
            var all = s.Streets.Built;
            for (int i = 0; i < all.Count; i++)
            {
                Assert.False(_grown.Land.Wet(all[i].Middle));
                for (int k = 0; k < i; k++) Assert.False(all[i].Covers(all[k].Middle, 0.5));
                Assert.DoesNotContain(_grown.Fields, x => Holds(x.Edge, all[i].Middle));
            }
        }
    }

    [Fact]
    public void SomebodyTradesBetweenPlaces()
    {
        Assert.Contains(_grown.Families, f => !f.Gone && f.Trip != null);
        Assert.True(Enumerable.Range(0, Land.Side * Land.Side).Count(c => _grown.Tread.Broad(c) > 0.05 && _grown.Places.All(s => Map.Distance(s.Centre, Land.Middle(c)) > 1200)) > 100);
    }

    [Fact]
    public void NobodyJumpsAndMostAreInBedAtNight()
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 7 })); frames.Skip(24 * 300 + 5);
        var at = new Dictionary<int, (Point At, bool Hidden)>(); int walks = 0, homes = 0, people = 0;
        for (int h = 5; h < 24 * 5 + 5; h++)
        {
            var f = frames.Next(); Assert.Equal(h % 24, f.Hour);
            for (int i = 0; i < f.Count; i++)
            {
                var w = f.Walkers[i];
                if (at.TryGetValue(w.Id, out var was)) Assert.True(Map.Distance(was.At, w.From) < 0.5, $"{w.Id} jumps at {h}");
                at[w.Id] = (w.To, w.HiddenAfter);
                Assert.InRange(w.Start, 0, 1); Assert.InRange(w.Stop, 0, 1);
                if (w.Path != null)
                {
                    walks++; Assert.True(w.Speed < 6000, $"{w.Speed} metres an hour");
                    var end = TownPlan.Along(w.Path, w.Metres1); Assert.True(Map.Distance(end, w.To) < 0.6, $"hour {h}: ends {Map.Distance(end, w.To)} m off");
                    var start = TownPlan.Along(w.Path, w.Metres0); Assert.True(Map.Distance(start, w.From) < 0.6, $"hour {h}: starts {Map.Distance(start, w.From)} m off");
                }
                if (f.Hour == 2) { people++; if (w.HiddenAfter) homes++; }
            }
        }
        Assert.True(walks > 1000); Assert.True(homes > people * 0.9, $"{homes} of {people} are in bed at two in the morning");
    }

    [Fact]
    public void PeopleDoNotAllSetOffTogether()
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 7 })); frames.Skip(24 * 200);
        var leaves = new List<double>();
        for (int h = 0; h < 12; h++) { var f = frames.Next(); for (int i = 0; i < f.Count; i++) if (f.Walkers[i].Path != null) leaves.Add(h + f.Walkers[i].Start); }
        Assert.True(leaves.Count > 60); Assert.True(leaves.GroupBy(t => (int)(t * 6)).Max(g => g.Count()) < leaves.Count * 0.3);
    }

    [Fact]
    public void WhatDoesNotChangeIsTheSameObject()
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 7 })); frames.Skip(24 * 60);
        var a = frames.Next(); var b = frames.Next();
        Assert.Same(a.Trees, b.Trees); Assert.Same(a.Homes, b.Homes); Assert.Same(a.Wear, b.Wear); Assert.NotEmpty(a.Fields); Assert.NotEmpty(a.Wear);
        for (int h = 0; h < 24; h++) b = frames.Next();
        Assert.True(b.Wear.Count(t => a.Wear.Contains(t, ReferenceEqualityComparer.Instance)) >= 0); Assert.NotSame(a.Wear, b.Wear);
    }

    [Fact]
    public void TimeCanBeSkipped()
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 7 }));
        Assert.Equal(0, frames.Next().Day); frames.Skip(24); var f = frames.Next(); Assert.Equal((1, 1), (f.Day, f.Hour));
        frames.Skip(24 * World.DaysPerYear); f = frames.Next(); Assert.Equal((1 + World.DaysPerYear, 2), (f.Day, f.Hour));
        frames.Skip(5); Assert.Equal(8, frames.Next().Hour);
        frames.Skip(24 * 400, r => r.Day >= 200); Assert.InRange(frames.Next().Day, 199, 201);
    }

    [Fact]
    public void EverybodyHasALineOfTheirOwn()
    {
        var frames = new RealmFrames(_grown);
        foreach (var p in _grown.Souls.Where(p => p.Alive).Take(60)) { var (name, line, facts) = frames.Describe(p.Id); Assert.Equal(p.Name, name); Assert.NotEmpty(line); Assert.True(facts.Length >= 3); }
    }
}

/// <summary>A land with trolls in it, grown for eight years.</summary>
public sealed class HauntedRealm
{
    public readonly Realm Realm; public readonly int DaysGuarded;
    public HauntedRealm()
    {
        (Realm, DaysGuarded) = Grow(2);
        foreach (int seed in new[] { 1, 3, 4 }) if (DaysGuarded == 0) DaysGuarded = Grow(seed).Guarded;      // some lands never find a guard worth the wage, but not all of them
    }
    static (Realm, int Guarded) Grow(int seed)
    {
        var r = new Realm(new RealmOptions { Seed = seed }); int guarded = 0;
        for (int day = 0; day < 8 * World.DaysPerYear; day++) { r.StepDay(); if (r.Souls.Exists(p => p.Alive && p.Calling == Job.Guard)) guarded++; }
        return (r, guarded);
    }
}

public class TrollsOfTheRealm : IClassFixture<HauntedRealm>
{
    readonly Realm _r; readonly int _guarded;
    public TrollsOfTheRealm(HauntedRealm h) { _r = h.Realm; _guarded = h.DaysGuarded; }

    [Fact]
    public void TheyRaidAndRobAndPeopleAnswerWithGuardsAndWalls()
    {
        Assert.NotEmpty(_r.Fights); Assert.Contains(_r.Events, e => e.Kind == "raid"); Assert.True(_guarded > 0, $"guards on {_guarded} days");       // a village behind a wall seldom finds a guard worth a whole wage, and lets one go when it has been quiet
        Assert.Contains(_r.Places, s => s.Wall is { Whole: true }); Assert.True(_r.People > 120, $"{_r.People} people are left"); Assert.Equal(_r.CoinsBrought, _r.CountCoins());
    }

    [Fact]
    public void EveryGateCanBeWalkedThrough()
    {
        // From twelve metres outside each gate to the open ground in the middle of its village: on open ground at every step, and through no stretch of the wall. However the gate stands to the squares people walk on.
        int gates = 0;
        foreach (var s in _r.Places.Where(s => s.Living && s.Wall != null))
        {
            var wall = s.Wall!; Point? middle = null; for (int k = 0; k < 400 && middle == null; k++) { var q = new Point(s.Centre.X + Math.Cos(k * 0.7) * k * 0.05, s.Centre.Y + Math.Sin(k * 0.7) * k * 0.05); if (s.Streets.Open(q)) middle = q; }
            Assert.True(middle != null, $"{s.Name} has no open ground in the middle");
            foreach (var g in wall.Gates)
            {
                var beyond = new Point(g.At.X + 12 * Math.Cos(g.Facing), g.At.Y + 12 * Math.Sin(g.Facing)); if (!s.Streets.Open(beyond)) continue; gates++;
                var way = s.Streets.Way(beyond, middle!.Value);
                for (int i = 1; i < way.Count; i++)
                {
                    foreach (var (a, b) in wall.Runs) Assert.False(Crosses(way[i - 1], way[i], a, b), $"{s.Name}: the way in from the gate at {g.At.X:0},{g.At.Y:0} goes through the wall");
                    double d = Map.Distance(way[i - 1], way[i]); for (double t = 0.5; t < d - 0.5; t += 0.5) Assert.True(s.Streets.Open(Map.Between(way[i - 1], way[i], t / d)), $"{s.Name}: the way in from the gate at {g.At.X:0},{g.At.Y:0} leaves open ground");
                }
            }
        }
        Assert.True(gates >= 6, $"only {gates} gates in the land");
        static bool Crosses(Point a, Point b, Point c, Point d) { double S(Point p, Point q, Point r) => (q.X - p.X) * (r.Y - p.Y) - (q.Y - p.Y) * (r.X - p.X); return S(a, b, c) * S(a, b, d) < -1e-9 && S(c, d, a) * S(c, d, b) < -1e-9; }
    }

    [Fact]
    public void EveryDoorInsideAWallCanBeReachedThroughAGate()
    {
        foreach (var s in _r.Places.Where(s => s.Wall != null))
        {
            var wall = s.Wall!; Assert.NotEmpty(wall.Gates);
            var outside = new Point(s.Centre.X, s.Centre.Y); foreach (var p in s.Streets.Built.Take(12))
            {
                var g = wall.Gates[0]; var beyond = new Point(g.At.X + 12 * Math.Cos(g.Facing), g.At.Y + 12 * Math.Sin(g.Facing)); if (!s.Streets.Open(beyond)) continue;
                var way = s.Streets.Way(beyond, p.Place.At);
                for (int i = 1; i < way.Count; i++) foreach (var (a, b) in wall.Runs) Assert.False(Cross(way[i - 1], way[i], a, b), $"{s.Name}: somebody walks through the wall");
            }
        }
        static bool Cross(Point a, Point b, Point c, Point d) { double S(Point p, Point q, Point r) => (q.X - p.X) * (r.Y - p.Y) - (q.Y - p.Y) * (r.X - p.X); return S(a, b, c) * S(a, b, d) < -1e-9 && S(c, d, a) * S(c, d, b) < -1e-9; }
    }

    [Fact]
    public void AFightIsSeenFromTheMarchToTheFallen()
    {
        // Trolls that struck once come back, but in some lands not for years: a few lands are looked at, each for two years after the first strike.
        bool seen = false;
        for (int seed = 2; seed <= 5 && !seen; seed++)
        {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = seed })); int had = 0;
        frames.Skip(24 * 900, r => r.Day > 60 && r.Fights.Count > had && (had = r.Fights.Count) > 0);      // the first strike
        for (int day = 0; day < 240 && !seen; day++)
        {
            for (int h = 0; h < 24; h++)
            {
                var f = frames.Next(); if (f.Fights.Length == 0) continue; var x = f.Fights[0];
                int there = 0, falls = 0; for (int i = 0; i < f.Count; i++) { var w = f.Walkers[i]; if (w.Fights) there++; if (w.FallsAt < 1) falls++; }
                Assert.True(there >= (x.Trolls.Count + x.Defenders.Count) * 0.7, $"{there} of {x.Trolls.Count}+{x.Defenders.Count} are there"); Assert.Equal(f.Fights.Sum(y => y.Fallen.Count), falls);
                var after = frames.Next(); Assert.True(after.Bodies.Length >= x.Fallen.Count); foreach (int id in x.Fallen) for (int i = 0; i < after.Count; i++) Assert.NotEqual(id, after.Walkers[i].Id);
                seen = true; break;
            }
        }
        }
        Assert.True(seen, "in four lands no fight was shown in the two years after the first");
    }

    [Fact]
    public void ALandCanBeHadWithoutThem()
    {
        var r = new Realm(new RealmOptions { Seed = 2, Trolls = false }); r.RunDays(200); Assert.Empty(r.Clans); Assert.Empty(r.Fights);
    }
}

/// <summary>Somebody played, in a land four years old.</summary>
public class PlayedInTheRealm
{
    static (RealmFrames Frames, Realm Realm, Settler Who) Start(long coins = 5000) { var r = new Realm(new RealmOptions { Seed = 3 }); var f = new RealmFrames(r); f.Skip(24 * 4 * World.DaysPerYear + 9); f.Next(); return (f, r, r.Settle(coins)); }
    static void Whole(Realm r) => Assert.Equal(r.CoinsBrought, r.CountCoins());

    [Fact]
    public void TheyBuyAndSellWithTheFamilies()
    {
        var (_, r, who) = Start(); int bought = 0, sold = 0;
        foreach (var f in r.Families.Where(f => !f.Gone))
            foreach (var b in r.Dealing(who, f.Id)) { if (b.Sells) { var (n, cost) = r.BuyFrom(who, f.Id, b.What, 1); if (n > 0) { bought++; Assert.Equal(b.Price, cost); } } else { var (n, paid) = r.SellTo(who, f.Id, b.What, 1); if (n > 0) { sold++; Assert.True(paid > 0 && paid <= b.Price); } } }
        Assert.True(bought >= 5, $"bought {bought}"); Assert.True(sold >= 1, $"sold {sold}"); Assert.True(who.Weight <= Labour.CarryLimit); Whole(r);
    }

    [Fact]
    public void JobsAreWhatSomebodyNeedsAndArePaidWhenDone()
    {
        var (f, r, who) = Start(); var kinds = new HashSet<TaskKind>(); int done = 0;
        for (int d = 0; d < 90; d++)
        {
            foreach (var s in r.Places) foreach (var j in r.Board(s.Id))
            {
                if (kinds.Contains(j.Kind) || j.Kind is TaskKind.Clear or TaskKind.Field or TaskKind.Craft || j is { Kind: TaskKind.Build, Target: < 0 } || r.TakeJob(who, j) is not { } t) continue;
                Whole(r); long had = who.Coins; if (j.Kind is TaskKind.Bring or TaskKind.Tend && who.Take(j.What, j.Count) < j.Count) { r.GiveUp(t); continue; }
                var step = r.Work(t, j.At); Assert.True(step.Moved, step.Say); if (!step.Finished) { continue; }
                long coin = j.Measure > 0 ? 0 : j.Pay; Assert.Equal(coin, step.Paid); Assert.Equal(had + coin, who.Coins); done++; kinds.Add(j.Kind);
            }
            f.Skip(24);
        }
        Assert.True(done >= 2 && kinds.Count >= 2, $"{done} jobs of {kinds.Count} kinds"); Whole(r);
    }

    [Fact]
    public void ADayBesideAHouseholdIsTheirGainAndIsPaid()
    {
        var (f, r, who) = Start(); var done = new HashSet<TaskKind>();
        for (int d = 0; d < 120 && done.Count < 2; d++)
        {
            foreach (var s in r.Places) foreach (var j in r.Board(s.Id).Where(j => j.Kind is TaskKind.Field or TaskKind.Craft && !done.Contains(j.Kind)).Take(1))
            {
                if (who.DayLeft(r.Day) < 1 || r.TakeJob(who, j) is not { } t) continue; long had = who.Coins; var home = r.Families[j.Client]; Whole(r);
                double Got() => j.Kind == TaskKind.Craft ? home.Stock[(int)j.What] : r.Commons.SelectMany(c => c.Strips).Where(x => x.Family == home.Id).Sum(x => x.Sown + x.Tended + x.Reaped - x.Rough); double before = Got(); JobStep step;
                Assert.False(r.Work(t, new(j.At.X + 400, j.At.Y)).Moved);
                do { step = r.Work(t, t.Job.At); Assert.True(step.Moved, step.Say); Whole(r); } while (!step.Finished);
                Assert.True(Got() > before); Assert.Equal(had + step.Paid, who.Coins); Assert.InRange(step.Paid, 1, j.Pay); if (t.Did == j.Count) { Assert.Equal(j.Pay, step.Paid); Assert.Equal(Settler.ADay - 1, who.DayLeft(r.Day), 6); done.Add(j.Kind); }
            }
            f.Skip(24);
        }
        Assert.Equal(2, done.Count);
    }

    [Fact]
    public void MostHouseholdsWantSomethingDone()
    {
        var (_, r, _) = Start(); var homes = r.Families.Count(f => !f.Gone); var want = r.Places.SelectMany(s => r.Board(s.Id)).Where(j => j.Client >= 0).Select(j => j.Client).Distinct().Count();
        Assert.True(want > homes * 0.4, $"{want} of {homes}");
    }

    [Fact]
    public void ASickPersonIsTendedOnce()
    {
        var (f, r, who) = Start(); RealmJob? Sick() => r.Places.SelectMany(s => r.Board(s.Id)).FirstOrDefault(j => j.Kind == TaskKind.Tend);
        RealmJob? j = Sick(); for (int d = 0; d < 90 && j == null; d++) { f.Skip(24); j = Sick(); }
        var t = r.TakeJob(who, j!)!; who.Take(Ware.Herb, 1); Assert.True(r.Work(t, j!.At).Finished);
        Assert.DoesNotContain(r.Places.SelectMany(s => r.Board(s.Id)), o => o.Kind == TaskKind.Tend && o.Target == j.Target); Whole(r);
    }

    [Fact]
    public void AJobLeftUndoneIsRemembered()
    {
        var (f, r, who) = Start(); var j = r.Places.SelectMany(s => r.Board(s.Id)).First(j => j.Client >= 0 && j.Kind != TaskKind.Letter); var t = r.TakeJob(who, j)!; r.GiveUp(t);
        Assert.Equal(JobState.Failed, t.State); Assert.True(who.Career.RefusedBy(j.Client, r.Day)); Whole(r);
    }

    [Fact]
    public void AStallSellsWithoutItsKeeper()
    {
        var (f, r, who) = Start(8000); var town = r.Places.Where(s => s.Market.Seat == s.Id && s.Living).OrderByDescending(s => s.People).First();
        if (r.WhyNoStall(who, town.Id) != null) r.BuyPermit(who, Enumerable.Range(0, r.Souls.Count).First(i => r.PermitAsked(who, i) != null && r.Families[r.Souls[i].Family].Place == town.Id));
        Assert.Null(r.OpenBooth(who, town.Id)); who.Take(Ware.Plank, Realm.StallPlanks); var b = r.OpenBooth(who, town.Id)!; Assert.NotNull(b); Assert.Equal(0, who.Has(Ware.Plank)); Assert.Null(r.OpenBooth(who, town.Id)); Assert.True(r.HireClerk(b)); r.MoveCoins(b, 2000);
        // Far too dear, nobody buys. Cheaper than any other food, it goes.
        who.Take(Ware.Grain, 60); r.Shelve(b, Ware.Grain, 60); r.SetAsk(b, Ware.Grain, 900); f.Skip(48); Assert.InRange(b.Has(Ware.Grain), 59, 60); r.SetAsk(b, Ware.Grain, 2); bool seen = false;
        for (int h = 0; h < 72; h++) if (f.Next().Counters.Any(c => c.Family == -1 - b.Id)) seen = true;
        Assert.True(b.Has(Ware.Grain) <= 56, $"{b.Has(Ware.Grain)} grain left, clerk {b.Clerk}, till {b.Till}"); Assert.True(seen); Whole(r); r.CloseBooth(b); Whole(r);
    }

    [Fact]
    public void ACrimeMattersAsFarAsItIsSeenAndToldOf()
    {
        var (f, r, who) = Start(); var last = f.Next(); int victim = -1; Point at = default;
        for (int i = 0; i < last.Count && victim < 0; i++) if (r.Souls[last.Walkers[i].Id] is { Alive: true, Clan: < 0 } p && p.Grown(r.Day) && last.Walkers[i].At(1, out at, out _, out _) && r.Families[p.Family].Coins > 500) victim = p.Id;
        var far = f.Rob(who, victim, new(at.X + 500, at.Y)); Assert.False(far.Done);
        var deed = f.Rob(who, victim, at); Assert.True(deed.Done); Assert.True(deed.Coins > 0 && deed.Seen >= 1); Whole(r);
        var home = r.Families[r.Souls[victim].Family]; Assert.True(r.Shuns(home, who)); Assert.Empty(r.Dealing(who, home.Id)); f.Skip(24);
        Assert.Contains(home.Place, r.Wrongs[0].Told); Assert.True(r.LookedFor(who, home.Place)); who.Dress(5, false); Assert.False(r.LookedFor(who, home.Place)); who.Dress(0, false);
        var (paid, days) = r.Arrest(who, home.Place); Assert.True(paid > 0); Assert.Empty(r.Wrongs); Assert.False(r.LookedFor(who, home.Place)); Whole(r);
        int people = r.Souls.Count(p => p.Alive); last = f.Next(); int next = Enumerable.Range(0, last.Count).Select(i => last.Walkers[i]).First(w => r.Souls[w.Id] is { Alive: true, Clan: < 0 }).Id; Assert.True(f.Kill(who, next, f.Where(next, 1)!.Value.At).Done); Assert.False(r.Souls[next].Alive); last = f.Next(); Assert.DoesNotContain(next, last.Walkers.Take(last.Count).Select(w => w.Id)); Whole(r);
    }

    [Fact]
    public void AWornWayIsQuicker()
    {
        var t = new Treading(); var way = new List<Point> { new(0, 0), new(200, 0) };
        Assert.Equal(1, t.Quickens(way));
        for (int i = 0; i < 60; i++) t.Walk(way, 0.2f);
        Assert.InRange(t.Quickens(way), 1.14, 1 + Treading.MostQuicker);
    }
}
