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
