using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>Greens come out of dug ground that has to be planted and fed, and an ox is only before one plough at a time.</summary>
public class GardensAndTeams
{
    static Realm Grown(int years, int seed = 3) { var r = new Realm(new RealmOptions { Seed = seed, Trolls = false }); r.RunDays(years * World.DaysPerYear); return r; }

    [Fact]
    public void GreensComeOutOfGardensThatTakeUpGround()
    {
        var r = Grown(6); while (r.Day % World.DaysPerYear != 70) r.StepDay(); var with = r.Families.Where(f => !f.Gone && f.Garden is { Size: > 5 }).ToList(); Assert.NotEmpty(with);
        foreach (var f in with)
        {
            var g = f.Garden!; Assert.InRange(g.Size, 1, Garden.Most + 1e-6); Assert.InRange(g.Sown, 0, g.Size + 1e-6); Assert.InRange(g.Heart, 0.29, 1.21); Assert.False(r.Land.Wet(g.At)); Assert.True(Map.Distance(g.At, r.HomeOf(f)) < 270);
            Assert.All(with.Where(o => o != f), o => Assert.True(Map.Distance(o.Garden!.At, g.At) >= Garden.Apart - 0.01));
        }
        Assert.Contains(with, f => f.Garden!.Ripe > 1); Assert.Contains(r.Families, f => !f.Gone && f.Dung > 1);
        // A garden nobody comes to gives less each year, and in the end it is grass again.
        Assert.True(with.Sum(f => f.Garden!.Sown) > 50);
    }

    [Fact]
    public void AnOxIsNotAtTwoPloughsAtOnce()
    {
        var r = Grown(8); while (r.Day % World.DaysPerYear != 0) r.StepDay(); double worked = 0;
        for (int d = 0; d < 25; d++) { var had = r.Families.ToDictionary(f => f, f => (f.Oxen, f.Horses)); r.StepDay(); foreach (var (f, (oxen, horses)) in had) { double day = r.OxDays(f); Assert.InRange(day, 0, Math.Max(oxen, f.Oxen) + Math.Max(horses, f.Horses) * Realm.HorsePulls + 1e-6); worked += day; } }      // a horse pulls too, and one bought that morning is theirs
        Assert.True(worked > 5, $"{worked:0.0} days of oxen at the plough in a spring");
    }

    [Fact]
    public void OxenAreSeenAtThePloughAndGardensByTheHouses()
    {
        var land = new RealmFrames(new Realm(new RealmOptions { Seed = 3 })); land.Skip(24 * (World.DaysPerYear * 8 + 5)); bool ploughs = false; for (int h = 0; h < 24 * 6 && !ploughs; h += 6) { land.Skip(5); ploughs = land.Next().Herds.Any(x => x is { Ploughs: true, Kind: Beast.Ox, Herder: >= 0 }); } Assert.True(ploughs);
        land.Skip(24 * 60); var beds = land.Next().Beds; Assert.NotEmpty(beds); Assert.Contains(beds, b => b.State == 2); Assert.Same(beds, land.Next().Beds);
    }

    [Fact]
    public void AHeapInTheOpenTemptsTheHungry()
    {
        var r = Grown(4); while (r.Season != 3) r.StepDay(); var s = r.Places.Where(p => p.Living).OrderByDescending(p => p.People).First(); var who = r.Settle(1000); Croft? x = null; for (int i = 0; i < 200 && x == null; i++) { double a = i * 2.4, q = 90 + i * 4; x = r.TakeGround(who, new(s.Centre.X + q * Math.Cos(a), s.Centre.Y + q * Math.Sin(a))); }
        Assert.NotNull(x); who.Take(Ware.Grain, 100); int put = r.PutDown(who, x!.At, Ware.Grain, 100); Assert.True(put > 50); var h = r.HoldingOf(who)!; string word = "";
        for (int d = 0; d < 40 && word == ""; d++) { foreach (int i in s.Families) { var f = r.Families[i]; Array.Clear(f.Stock); f.Coins = 0; f.Hunger = 1; f.Short = 1; foreach (int m in f.Members) r.Souls[m].Health = 0.2; } int had = h.Has(Ware.Grain); r.StepDay(); if (h.Word.Contains("in the night")) { word = h.Word; Assert.True(h.Has(Ware.Grain) < had); } }
        Assert.NotEqual("", word);
    }
}
