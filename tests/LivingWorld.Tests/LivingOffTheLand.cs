using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>The player finds food in the wild, has to eat it in time, sleeps somewhere, and has a stall that buys.</summary>
public class LivingOffTheLand
{
    static Realm Grown(int years, int seed = 3) { var r = new Realm(new RealmOptions { Seed = seed, Trolls = false }); r.RunDays(years * World.DaysPerYear); return r; }
    static Point Bank(Realm r) { for (int c = 0; ; c++) if (r.Land.Kind[c] == Terrain.River) { var p = Land.Middle(c); for (int a = 0; a < 8; a++) { var q = new Point(p.X + 19 * Math.Cos(a * 0.785), p.Y + 19 * Math.Sin(a * 0.785)); if (!r.Land.Wet(q) && r.ByWater(q)) return q; } } }

    [Fact]
    public void WhatTheyCatchComesOutOfTheWater()
    {
        var r = new Realm(new RealmOptions { Seed = 3 }); var who = r.Settle(0); var at = Bank(r); int s = WildStock.Of(at); double left = r.WildStock.Left(Wild.Fish, s);
        int all = 0; for (int i = 0; i < 20; i++) all += r.Seek(who, Wild.Fish, at).Count; Assert.InRange(all, 25, 52); Assert.Equal(all, who.Has(Ware.Fish)); Assert.Equal(left - all, r.WildStock.Left(Wild.Fish, s), 0);
        r.WildStock.Take(Wild.Fish, s, 1e9); Assert.Equal(0, r.Seek(who, Wild.Fish, at).Count); Assert.Equal(all, who.Has(Ware.Fish));
    }

    [Fact]
    public void GameIsInTheWoodsAndTakesSomethingToHuntWith()
    {
        var r = new Realm(new RealmOptions { Seed = 3 }); var who = r.Settle(0); var wood = Land.Middle(Array.FindIndex(r.Land.Trees, t => t > 200)); var open = Land.Middle(Enumerable.Range(0, r.Land.Trees.Length).First(c => r.Land.Trees[c] == 0 && !r.Land.Wet(Land.Middle(c))));
        Assert.Equal(0, r.Seek(who, Wild.Game, open).Count); int tries = 0; while (who.Has(Ware.Meat) == 0 && tries++ < 60) r.Seek(who, Wild.Game, wood);
        Assert.True(who.Has(Ware.Meat) > 0); Assert.True(who.Has(Ware.Hide) > 0); for (int i = 0; i < 5; i++) r.Seek(who, Wild.Greens, wood); Assert.True(who.Has(Ware.Greens) > 5);
    }

    [Fact]
    public void FoodGoesBadAndGrainKeeps()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false }); var who = r.Settle(0); who.Take(Ware.Fish, 40); who.Take(Ware.Grain, 40); r.RunDays(8);
        Assert.InRange(who.Has(Ware.Fish), 0, 27); Assert.InRange(who.Has(Ware.Grain), 38, 40);
    }

    [Fact]
    public void ABedIsPaidForEachNightAndKeepsTheFrostOff()
    {
        var r = Grown(4); while (r.Season != 3) r.StepDay(); var place = r.Places.Where(p => p.Living).OrderByDescending(p => r.Beds(r.Settle(0), p.Id).Count).First();
        var warm = r.Settle(5000); var cold = r.Settle(0); var fire = r.Settle(0); foreach (var w in new[] { warm, cold, fire }) w.Take(Ware.Grain, 30); fire.Take(Ware.Log, 9);
        var bed = r.Beds(warm, place.Id)[0]; Assert.True(r.TakeBed(warm, bed.Family)); warm.Restore(40); long coins = r.CountCoins(), had = warm.Coins; r.RunDays(3);
        Assert.Equal(Night.Bed, warm.Slept); Assert.Equal(had - 3 * bed.Price, warm.Coins); Assert.True(warm.Health > 80); Assert.Equal(r.CoinsBrought, r.CountCoins());
        Assert.Equal(Night.Frozen, cold.Slept); Assert.True(cold.Health < 80); Assert.Equal(Night.Fire, fire.Slept); Assert.Equal(0, fire.Has(Ware.Log)); Assert.Equal(100, fire.Health);
        var poor = r.Settle(bed.Price); if (r.Beds(poor, place.Id).Exists(b => b.Family == bed.Family && b.Price <= poor.Coins)) { Assert.True(r.TakeBed(poor, bed.Family)); r.RunDays(2); Assert.Equal(-1, poor.Bed); }
    }

    [Fact]
    public void AStallBuysWhatItWasToldToUpToItsPriceOutOfTheTill()
    {
        var r = Grown(5); var who = r.Settle(20_000); who.Take(Ware.Plank, Realm.StallPlanks); var s = r.Places.Where(p => p.Living && p.Market.Seat == p.Id).OrderByDescending(p => p.People).First(); var b = r.OpenBooth(who, s.Id)!; r.MoveCoins(b, 15_000); Assert.True(r.HireClerk(b));
        Assert.True(r.SetBid(b, Ware.Grain, 30, (int)(s.Market.Price[0] * 1.5) + 1)); Assert.True(r.SetBid(b, Ware.Cheese, 20, 1)); Assert.False(r.SetBid(b, Ware.Building, 5, 50));
        r.RunDays(6); Assert.InRange(b.Has(Ware.Grain), 1, 30); Assert.True(b.Till < 15_000); Assert.Equal(r.CoinsBrought, r.CountCoins());
        r.SetBid(b, Ware.Grain, 0, 0); Assert.Equal(0, b.Wanted(Ware.Grain));
    }
}
