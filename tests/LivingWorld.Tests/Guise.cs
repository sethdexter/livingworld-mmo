using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>Going unknown: a hood and other clothes are things, they hide what strangers saw, and hiding costs trust.</summary>
public class Guise
{
    static (RealmFrames Frames, Realm Realm, Settler Who) Start(long coins = 5000) { var r = new Realm(new RealmOptions { Seed = 3 }); var f = new RealmFrames(r); f.Skip(24 * 4 * World.DaysPerYear + 9); f.Next(); return (f, r, r.Settle(coins)); }
    static void Whole(Realm r) => Assert.Equal(r.CoinsBrought, r.CountCoins());
    /// <summary>Somebody grown who is out of doors now, of a family with coin, that the test may also ask to sell something.</summary>
    static (int Victim, Point At) Somebody(RealmFrames f, Realm r, Settler who, bool sells = false)
    {
        for (int h = 0; h < 48; h++)
        {
            var last = f.Next();
            for (int i = 0; i < last.Count; i++) if (r.Souls[last.Walkers[i].Id] is { Alive: true, Clan: < 0 } p && p.Calling != Job.Guard && p.Grown(r.Day) && last.Walkers[i].At(1, out var at, out _, out _) && r.Families[p.Family].Coins > 500 && (!sells || r.Dealing(who, p.Family).Count(b => b.Sells && b.Price < 200) > 0)) return (p.Id, at);
        }
        throw new Exception("nobody about");
    }

    [Fact]
    public void AHoodIsALengthOfClothAndOtherClothesAreASetOfThem()
    {
        var (_, r, who) = Start(); Assert.False(r.Hood(who, true).Done); Assert.False(who.Hooded); Assert.False(r.MakeHood(who).Done); who.Take(Ware.Cloth, 2);
        Assert.True(r.MakeHood(who).Done); Assert.Equal(1, who.Has(Ware.Cloth)); Assert.False(r.MakeHood(who).Done); Assert.True(r.Hood(who, true).Done); Assert.True(who.Hooded); Assert.False(r.Hood(who, true).Done); Assert.True(r.Hood(who, false).Done); Assert.False(who.Hooded);
        int look = who.Look; Assert.False(r.ChangeClothes(who).Done); Assert.Equal(look, who.Look); who.Take(Ware.Clothes, 1); Assert.True(r.ChangeClothes(who).Done); Assert.NotEqual(look, who.Look); Assert.Equal(0, who.Has(Ware.Clothes)); Assert.False(r.ChangeClothes(who).Done);
        var back = Keeping.Read(Keeping.Write(new Kept { Land = new RealmFrames(r), You = who })); Assert.True(back.You!.HasHood); Assert.Equal(who.Look, back.You.Look);
    }

    [Fact]
    public void PeopleOfTheLandPutTheirHoodsUpAgainstTheCold()
    {
        var r = new Realm(new RealmOptions { Seed = 3 }); var f = new RealmFrames(r); f.Skip(24 * 2 * World.DaysPerYear); var share = new double[4, 2];
        for (int season = 0; season < 4; season++)
        {
            foreach (var (night, hours) in new[] { (0, 12), (1, 10) }) { f.Skip(hours); var now = f.Next(); Assert.Equal(season, now.Season); var them = now.Walkers.Take(now.Count).Where(w => w.Look is Look.Commoner or Look.Child).ToList(); share[season, night] = them.Count(w => w.Hooded) / (double)them.Count; Assert.DoesNotContain(now.Walkers.Take(now.Count), w => w.Hooded && w.Look is Look.Guard or Look.Troll && w.Hooded); }
            f.Skip(24 * 30 - 24);
        }
        // In winter most of them, but never all; on a summer's day a few. So whoever has a hood up is nobody out of the way.
        Assert.InRange(share[3, 0], 0.5, 0.97); Assert.InRange(share[1, 0], 0.005, 0.15); for (int s = 0; s < 4; s++) Assert.True(share[s, 1] >= share[s, 0]);
    }

    [Fact]
    public void WhatStrangersSawSticksToTheClothesAndGoesWithThem()
    {
        var (f, r, who) = Start(); var (victim, at) = Somebody(f, r, who); var deed = f.Rob(who, victim, at); Assert.True(deed.Done && deed.Seen >= 1); var home = r.Families[r.Souls[victim].Family]; f.Skip(24);
        Assert.Contains(home.Place, r.Wrongs[0].Told); Assert.DoesNotContain(home.Place, r.Wrongs[0].Named); Assert.True(r.LookedFor(who, home.Place)); Assert.True(r.Shuns(home, who)); Assert.Equal((0, 1), (r.SoughtIn(who).Named, Math.Min(1, r.SoughtIn(who).Described)));
        // A hood does nothing about clothes. Other clothes do, and they have to be had first.
        who.Take(Ware.Cloth, 1); r.MakeHood(who); r.Hood(who, true); Assert.True(r.LookedFor(who, home.Place)); r.Hood(who, false);
        Assert.False(r.ChangeClothes(who).Done); Assert.True(r.LookedFor(who, home.Place)); who.Take(Ware.Clothes, 1); Assert.True(r.ChangeClothes(who).Done);
        Assert.False(r.LookedFor(who, home.Place)); Assert.False(r.Shuns(home, who)); Assert.Equal(0, r.SoughtIn(who).Described); Whole(r);
    }

    [Fact]
    public void WhoeverKnowsTheFaceNamesItWhateverTheyWearAndFrightenedGuardsLookUnderHoods()
    {
        var (f, r, who) = Start(20_000); var (victim, at) = Somebody(f, r, who, true); var home = r.Families[r.Souls[victim].Family]; var s = r.Places[home.Place];
        for (int n = 0; n < 40 && who.DealingsWith(home.Id) < Justice.KnowsWell; n++) { var b = r.Dealing(who, home.Id).Where(x => x.Sells).OrderBy(x => x.Price).FirstOrDefault(); if (b.Count < 1 || r.BuyFrom(who, home.Id, b.What, 1).Count < 1) break; }
        Assert.True(who.DealingsWith(home.Id) >= Justice.KnowsWell, $"{who.DealingsWith(home.Id)} dealings"); (victim, at) = (victim, f.Where(victim, 1)!.Value.At);
        var deed = f.Rob(who, victim, at); Assert.True(deed.Done, deed.Say); f.Skip(24); Assert.Contains(home.Place, r.Wrongs[0].Named); Assert.True(r.FineOn(who, home.Place) > 0); Assert.True(r.SoughtIn(who).Named >= 1);   // news goes with whoever travels
        // Other clothes do not help against a name. A hood does with the guards, as long as the place is not afraid enough to look under it.
        who.Take(Ware.Clothes, 1); r.ChangeClothes(who); Assert.True(r.LookedFor(who, home.Place)); who.Take(Ware.Cloth, 1); r.MakeHood(who); r.Hood(who, true);
        s.Dread = 0; bool calm = r.FearOfStrangers(s) <= 0.5; if (calm) Assert.False(r.LookedFor(who, home.Place)); s.Dread = 1; Assert.True(r.FearOfStrangers(s) > 0.5); Assert.True(r.LookedFor(who, home.Place));
        // And the family that knows them knows them under it.
        Assert.True(r.Shuns(home, who)); Whole(r);
    }

    [Fact]
    public void WhereAPlaceIsAfraidTheCarefulWillNotDealWithAFaceTheyCannotSee()
    {
        var (_, r, who) = Start(); var s = r.Places.Where(p => p.Living).OrderByDescending(p => p.People).First(); who.Take(Ware.Cloth, 1); r.MakeHood(who);
        s.Dread = 1; Assert.Equal(0, r.WaryIn(who, s).Wont); r.Hood(who, true); var afraid = r.WaryIn(who, s); Assert.InRange(afraid.Wont, 2, afraid.Of - 1);
        s.Dread = 0; var calm = r.WaryIn(who, s); Assert.True(calm.Wont < afraid.Wont, $"{calm.Wont} of {calm.Of} when calm, {afraid.Wont} when afraid");
        s.Dread = 1; var one = s.Families.Select(i => r.Families[i]).First(x => r.Wary(x, who)); Assert.Empty(r.Dealing(who, one.Id)); r.Hood(who, false); Assert.False(r.Wary(one, who));
    }
}
