using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>Those who play deal with each other: at a stall somebody minds, and from hand to hand.</summary>
public class Dealing
{
    [Fact]
    public void OneBuysAndSellsAtAnothersStallAtItsOwnPricesAndTheTownTakesItsDues()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false }); r.RunDays(3 * World.DaysPerYear); var s = r.Places.Where(p => p.Living && p.Market.Seat == p.Id).OrderByDescending(p => p.People).First();
        var keeper = r.Settle(30_000); keeper.Take(Ware.Plank, Realm.StallPlanks); keeper.Take(Ware.Log, 10); var b = r.OpenBooth(keeper, s.Id)!; Assert.Equal(10, r.Shelve(b, Ware.Log, 10)); Assert.True(r.SetAsk(b, Ware.Log, 40)); r.MoveCoins(b, 5_000);
        var who = r.Settle(1_000); who.Take(Ware.Grain, 30);
        // Nobody behind it, nobody served. And nobody buys at their own stall this way.
        Assert.False(r.Serves(b, who)); Assert.Empty(r.DealingAt(who, b)); Assert.Equal((0, 0L), r.BuyAt(who, b, Ware.Log, 2)); Assert.True(r.HireClerk(b)); Assert.True(r.Serves(b, who)); Assert.False(r.Serves(b, keeper));
        Assert.True(r.SetBid(b, Ware.Grain, 20, 7)); var deals = r.DealingAt(who, b); Assert.Contains(new Bargain(Ware.Log, true, 10, 40), deals); Assert.Contains(new Bargain(Ware.Grain, false, 20, 7), deals);
        long coins = r.CountCoins(), till = b.Till, chest = s.Treasury;
        var (n, cost) = r.BuyAt(who, b, Ware.Log, 3); Assert.Equal((3, 120L), (n, cost)); Assert.Equal(3, who.Has(Ware.Log)); Assert.Equal(7, b.Has(Ware.Log)); Assert.Equal(880, who.Coins);
        long dues = s.Treasury - chest; Assert.Equal((long)(120 * s.Dues), dues); Assert.Equal(till + 120 - dues, b.Till); Assert.Equal(coins, r.CountCoins());
        // No more than they can pay for, and no more than is there.
        Assert.Equal(7, r.BuyAt(who, b, Ware.Log, 50).Count); Assert.Equal(0, b.Has(Ware.Log)); Assert.Equal((0, 0L), r.BuyAt(who, b, Ware.Log, 1));
        // Selling: at the stall's bid, up to what it wants, and the seller bears the dues.
        till = b.Till; chest = s.Treasury; long had = who.Coins; var (m, paid) = r.SellAt(who, b, Ware.Grain, 30); Assert.Equal(20, m); Assert.Equal(10, who.Has(Ware.Grain)); Assert.Equal(20, b.Has(Ware.Grain));
        Assert.Equal(till - 140, b.Till); Assert.Equal(140 - (long)(140 * s.Dues), paid); Assert.Equal(had + paid, who.Coins); Assert.Equal(chest + 140 - paid, s.Treasury); Assert.Equal((0, 0L), r.SellAt(who, b, Ware.Grain, 5)); Assert.True(b.Ask(Ware.Grain) > 0);
        // A stall with an empty till buys nothing.
        r.MoveCoins(b, -b.Till); Assert.True(r.SetBid(b, Ware.Grain, 40, 7)); Assert.Equal((0, 0L), r.SellAt(who, b, Ware.Grain, 5)); Assert.Equal(coins, r.CountCoins());
        // It is all still there after saving.
        var back = Keeping.Read(Keeping.Write(new Kept { Land = new RealmFrames(r), You = who })).Land.Realm; Assert.Equal(20, back.Booths[b.Id].Has(Ware.Grain)); Assert.Equal(coins, back.CountCoins());
    }

    [Fact]
    public void AVillagersHouseholdHasTheUseOfWhatItIsGiven()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false }); r.RunDays(20); var a = r.Settle(50_000); a.Take(Ware.Bread, 9); var f = r.Families.First(f => !f.Gone && f.Members.Count > 1); int who = f.Members[0]; long coins = r.CountCoins(), theirs = f.Coins; float had = f.Stock[(int)Ware.Bread];
        Assert.Equal(1, r.GiveTo(a, who, Ware.Bread, 1)); Assert.Equal(8, a.Has(Ware.Bread)); Assert.Equal(had + 1, f.Stock[(int)Ware.Bread], 3); Assert.Equal(8, r.GiveTo(a, who, Ware.Bread, 99)); Assert.Equal(0, r.GiveTo(a, who, Ware.Bread, 1)); Assert.Equal(0, r.GiveTo(a, who, Ware.Lodging, 1));
        // A coin is taken and forgotten; a day's pay is remembered.
        int known = a.DealingsWith(f.Id); Assert.Equal(1, r.GiveCoinsTo(a, who, 1)); Assert.Equal(known, a.DealingsWith(f.Id)); long day = (long)Math.Ceiling((double)r.Places[f.Place].Market.DaysPay); Assert.Equal(day, r.GiveCoinsTo(a, who, day)); Assert.Equal(known + 1, a.DealingsWith(f.Id));
        Assert.Equal(theirs + 1 + day, f.Coins); Assert.Equal(coins, r.CountCoins()); Assert.Equal(0, r.GiveCoinsTo(a, who, -5)); Assert.Equal(0, r.GiveCoinsTo(a, -1, 5)); a.Lodges = true; Assert.Equal(0, r.GiveCoinsTo(a, who, 5));
    }

    [Fact]
    public void TwoWhoStandTogetherHandEachOtherGoodsAndCoins()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false }); r.RunDays(20); var s = r.Places.First(p => p.Living); var a = r.Settle(500); var b = r.Settle(0); a.Take(Ware.Bread, 12); long coins = r.CountCoins();
        Assert.True(r.Beside(a, b)); Assert.False(r.Beside(a, a)); Assert.Equal(5, r.Give(a, b, Ware.Bread, 5)); Assert.Equal(7, a.Has(Ware.Bread)); Assert.Equal(5, b.Has(Ware.Bread));
        Assert.Equal(7, r.Give(a, b, Ware.Bread, 99)); Assert.Equal(0, r.Give(a, b, Ware.Bread, 1)); Assert.Equal(0, r.Give(a, b, Ware.Lodging, 1)); Assert.Equal(0, r.Give(a, a, Ware.Bread, 1));
        Assert.Equal(200, r.GiveCoins(a, b, 200)); Assert.Equal(300, r.GiveCoins(a, b, 5_000)); Assert.Equal(0, r.GiveCoins(a, b, 1)); Assert.Equal(0, r.GiveCoins(b, a, -5)); Assert.Equal(500, b.Coins); Assert.Equal(coins, r.CountCoins());
        // No more than the other can carry.
        a.Take(Ware.Stone, 1); while (b.Take(Ware.Stone, 1) == 1) { } Assert.Equal(0, r.Give(a, b, Ware.Stone, 1)); Assert.Equal(1, a.Has(Ware.Stone));
        // Once the land knows where they stand, they have to stand together. Somebody nobody is playing takes nothing.
        r.Drink(a, s.Centre); r.Drink(b, new Point(s.Centre.X + 3, s.Centre.Y)); Assert.True(r.Beside(a, b)); Assert.Equal(100, r.GiveCoins(b, a, 100));
        r.Drink(b, new Point(s.Centre.X + 40, s.Centre.Y)); Assert.False(r.Beside(a, b)); Assert.Equal(0, r.GiveCoins(b, a, 100)); Assert.Equal(0, r.Give(b, a, Ware.Bread, 1));
        r.Drink(b, s.Centre); b.Lodges = true; Assert.Equal(0, r.GiveCoins(a, b, 10)); b.Lodges = false; Assert.Equal(10, r.GiveCoins(a, b, 10)); Assert.Equal(coins, r.CountCoins());
        var outsider = new Realm(new RealmOptions { Seed = 4, Trolls = false }).Settle(50); Assert.Equal(0, r.GiveCoins(outsider, a, 10)); Assert.Equal(0, r.GiveCoins(a, outsider, 10));
    }

    [Fact]
    public void SellHorseWithGoodsThatExceedFootLimitIsRejectedWithoutCoinLoss()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false }); r.RunDays(3 * World.DaysPerYear);
        var who = r.Settle(50_000); who.Measured = true;
        typeof(Settler).GetProperty("HasHorse")!.SetValue(who, true);
        var s = r.Places.Where(p => p.Living && p.Market.Seat == p.Id).OrderByDescending(p => p.People).First();
        var at = s.Centre;
        var bid = r.HorseFetches(who, at); Assert.NotNull(bid);
        var f = r.Families[bid!.Value.Family];
        var deal = r.Dealing(who, f.Id).FirstOrDefault(b => b.Sells && b.Count > 0 && Settler.Heft(b.What) > 0);
        // Ensure household has enough heavy goods to tip who over foot limit while fitting with saddlebags.
        var ware = deal.Count > 0 ? deal.What : Ware.Stone;
        f.Stock[(int)ware] = Math.Max(f.Stock[(int)ware], 60);
        if (f.Ask[(int)ware] == 0) f.Ask[(int)ware] = 10;
        var offer = r.Trading(who, f.Id).First(b => b.Sells && b.What == ware && b.Count > 0);
        double heft = Settler.Heft(ware);
        int take = Math.Min(offer.Count, Math.Max(1, (int)Math.Ceiling((who.Limit - Settler.InTheBags - who.Weight + 1) / heft)));
        // Load who just below foot limit so taking `take` stays inside saddlebags but fails once horse is sold.
        while (who.Weight + take * heft <= who.Limit - Settler.InTheBags && who.Take(Ware.Stone, 1) == 1) { }
        var swap = new Swap(); swap.Gets[(int)ware] = take; swap.Terms.Add($"sellhorse.{f.Id}"); swap.Coins = Math.Max(0, (long)take * offer.Price - bid.Value.Price);
        long coins = r.CountCoins(), had = who.Coins;
        Assert.Equal("You cannot carry all that.", r.Trade(who, f.Id, swap, at));
        Assert.True(who.HasHorse); Assert.Equal(had, who.Coins); Assert.Equal(coins, r.CountCoins());
    }
}
