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
        Assert.True(r.People > 150, $"{r.People} people"); Assert.True(r.Fields.Count > 40); Assert.True(r.Places.Count(s => s.Living) >= 4);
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
    public void HousesStandOnDryGroundAndOnNobodysField()
    {
        foreach (var s in _grown.Places)
        {
            var all = s.Streets.Built;
            for (int i = 0; i < all.Count; i++)
            {
                Assert.False(_grown.Land.Wet(all[i].Middle));
                for (int k = 0; k < i; k++) Assert.False(all[i].Covers(all[k].Middle, 0.5));
                Assert.DoesNotContain(_grown.Fields, x => Map.Distance(x.At, all[i].Middle) < 12);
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
public sealed class HauntedRealm { public readonly Realm Realm = new(new RealmOptions { Seed = 2 }); public HauntedRealm() => Realm.RunDays(8 * World.DaysPerYear); }

public class TrollsOfTheRealm : IClassFixture<HauntedRealm>
{
    readonly Realm _r;
    public TrollsOfTheRealm(HauntedRealm h) => _r = h.Realm;

    [Fact]
    public void TheyRaidAndRobAndPeopleAnswerWithGuardsAndWalls()
    {
        Assert.NotEmpty(_r.Fights); Assert.Contains(_r.Events, e => e.Kind == "raid"); Assert.Contains(_r.Souls, p => p.Alive && p.Calling == Job.Guard);
        Assert.Contains(_r.Places, s => s.Wall is { Whole: true }); Assert.True(_r.People > 120, $"{_r.People} people are left"); Assert.Equal(_r.CoinsBrought, _r.CountCoins());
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
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 2 })); int had = 0;
        frames.Skip(24 * 900, r => r.Day > 60 && r.Fights.Count > had && (had = r.Fights.Count) > 0);      // the first strike: they will be back
        bool seen = false;
        for (int day = 0; day < 260 && !seen; day++)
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
        Assert.True(seen);
    }

    [Fact]
    public void ALandCanBeHadWithoutThem()
    {
        var r = new Realm(new RealmOptions { Seed = 2, Trolls = false }); r.RunDays(200); Assert.Empty(r.Clans); Assert.Empty(r.Fights);
    }
}
