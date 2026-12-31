using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>Horses come over the hills or are foaled here, eat corn when they work, and are kept by those they are worth it to.</summary>
public class Horses
{
    static Realm Again(Realm r) => Keeping.Read(Keeping.Write(new Kept { Land = new RealmFrames(r) })).Land.Realm;

    [Theory, InlineData(1), InlineData(3)]
    public void EveryHorseCameFromSomewhereAndWentSomewhere(int seed)
    {
        var r = new Realm(new RealmOptions { Seed = seed });
        for (int day = 0; day < 10 * World.DaysPerYear; day++) { r.StepDay(); if (day % 30 == 0) Assert.Equal(r.HorsesCame + r.HorsesFoaled - r.HorsesDied - r.HorsesLeft, r.Horses); }
        Assert.True(r.HorsesCame > 0); Assert.True(r.Horses < r.People / 4); Assert.Equal(r.CoinsBrought, r.CountCoins());
    }

    [Fact]
    public void ATraderWithAHorseGetsFurtherInADayAndItEatsTheirCorn()
    {
        var r = new Realm(new RealmOptions { Seed = 2, Trolls = false }); r.RunDays(3 * World.DaysPerYear); int seen = 0;
        for (int day = 0; day < 200 && seen < 3; day++)
        {
            r.StepDay(); if (r.Families.Find(f => f.Trip is { Packed: true, Stays: < 0, Homeward: false, Gone: 0 } t && t.Metres > 17_000 / 2.0 && f.Horses == 0) is not { } f) continue;
            Realm slow = Again(r), quick = Again(r); quick.Families[f.Id].Horses = 1; quick.Families[f.Id].Stock[(int)Ware.Grain] += 50; slow.Families[f.Id].Stock[(int)Ware.Grain] += 50; slow.StepDay(); quick.StepDay();
            if (slow.Families[f.Id].Trip is not { Homeward: false } a || quick.Families[f.Id].Trip is not { Homeward: false } b || a.Gone >= a.Metres - 1) continue;      // the one on foot is not there yet: a day's going can be compared
            // Where the horse has brought them all the way, they are further by what the one on foot still has to go.
            seen++; Assert.True(b.Gone >= b.Metres - 1 ? b.Gone > a.Gone : b.Gone > a.Gone * 1.02, $"{b.Gone:0} m against {a.Gone:0}"); Assert.True(quick.Families[f.Id].Stock[(int)Ware.Grain] < slow.Families[f.Id].Stock[(int)Ware.Grain] - 1);
        }
        Assert.True(seen > 0);
    }

    [Fact]
    public void ThePlayerBuysRidesFeedsAndSellsOne()
    {
        var r = new Realm(new RealmOptions { Seed = 3 }); r.RunDays(5 * World.DaysPerYear); var s = r.Places.Where(p => p.Living).OrderByDescending(p => p.People).First(); var f = r.Families[s.Families.First(i => r.Families[i].Trip == null)]; f.Horses = 1;
        var who = r.Settle(500_000); long coins = r.CountCoins(); var (family, price) = r.HorsesFor(who, s.Centre).First(x => x.Family == f.Id); int limit = who.Limit;
        Assert.Equal(0, who.Swifter); Assert.True(r.BuyHorse(who, s.Centre, family)); Assert.Equal(500_000 - price, who.Coins); Assert.Equal(coins, r.CountCoins()); Assert.Equal(limit + Settler.InTheBags, who.Limit); Assert.Equal(0, f.Horses);
        var at = s.Centre; Assert.Null(r.LeaveHorse(who, at, 0)); Assert.False(r.Mount(who, true)); Assert.Equal(limit, who.Limit); Assert.NotNull(r.TakeHorse(who, new(at.X + 20, at.Y)));
        Assert.Equal(at, Again(r).Settlers[^1].HorseStays); Assert.Null(r.TakeHorse(who, at)); Assert.Equal(limit + Settler.InTheBags, who.Limit);
        Assert.True(r.Mount(who, true)); Assert.InRange(who.Swifter, 0.5, 1); who.Take(Ware.Grain, 40); r.StepDay(); Assert.Equal(37, who.Has(Ware.Grain)); Assert.True(who.HorseFed > 0.6);
        who.Spend(Ware.Grain, 37); for (int i = 0; i < 9 && who.HasHorse; i++) r.StepDay(); if (who.HasHorse) { Assert.True(who.HorseFed < 0.6); Assert.NotEqual("", who.HorseWord); if (r.HorseFetches(who, s.Centre) is { } to) { long had = who.Coins; Assert.True(r.SellHorse(who, s.Centre)); Assert.Equal(had + to.Price, who.Coins); Assert.False(who.HasHorse || who.Riding); } }
    }
}
