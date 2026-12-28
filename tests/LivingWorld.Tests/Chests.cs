using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>A chest on a floor of one's own: what it takes, what it keeps, and who comes for what is in it.</summary>
public class Chests
{
    static Realm Grown(int seed, int years) { var r = new Realm(new RealmOptions { Seed = seed }); r.RunDays(years * World.DaysPerYear); return r; }
    /// <summary>Nine free squares in a block, as near the well as there is room and in nobody's way.</summary>
    static Point[] Nine(Realm r, Settler who, Settlement place, bool rented = false)
    {
        for (int i = 0; i < 900; i++)
        {
            var p = new Point(place.Centre.X + (10 + i * 0.2) * Math.Cos(i * 2.4), place.Centre.Y + (10 + i * 0.2) * Math.Sin(i * 2.4));
            var all = Enumerable.Range(0, 9).Select(k => new Point(Math.Round(p.X / 2) * 2 + 1 + 2 * (k % 3), Math.Round(p.Y / 2) * 2 + 1 + 2 * (k / 3))).ToArray();
            if (all.All(c => r.WhyNotBuild(who, c) == null) && r.WouldBeInTheWay(who, all) == null && (!rented || r.GroundRent(all[4]) > 0)) return all;
        }
        throw new Xunit.Sdk.XunitException("no room for nine squares");
    }
    /// <summary>A land, somebody in it, and their chest in its biggest village: in the middle of nine squares of their own, or on one square by itself.</summary>
    static (Realm R, Settler Who, Settlement Place, Point At, Chest C) WithChest(int seed, bool walled, long coins = 5000, int years = 2, bool rented = false)
    {
        var r = Grown(seed, years); var who = r.Settle(coins); var place = r.Places.Where(p => p.Living).OrderByDescending(p => p.People).First(); var patch = Nine(r, who, place, rented); var mid = patch[4];
        r.SetBuilt(who, walled ? patch : new[] { mid }); who.Take(Ware.Plank, Realm.PlanksForAChest); if (who.Has(Ware.Tool) < 1) who.Take(Ware.Tool, 1); var c = r.MakeChest(who, mid); Assert.NotNull(c); return (r, who, place, mid, c!);
    }

    [Fact]
    public void AChestWantsAFloorOfOnesOwnAndKeepsWhatIsPutInIt()
    {
        var r = Grown(1, 2); var who = r.Settle(5000); var place = r.Places.Where(p => p.Living).OrderByDescending(p => p.People).First(); var patch = Nine(r, who, place); var mid = patch[4];
        // No floor, no chest. Then a tool, then planks, and they are used up.
        who.Take(Ware.Plank, Realm.PlanksForAChest); if (who.Has(Ware.Tool) < 1) who.Take(Ware.Tool, 1); Assert.Contains("floor of your own", r.WhyNoChest(who, mid)); Assert.Null(r.MakeChest(who, mid)); r.SetBuilt(who, patch);
        who.Spend(Ware.Plank, 1); Assert.Contains("planks", r.WhyNoChest(who, mid)); who.Take(Ware.Plank, 1); Assert.Null(r.WhyNoChest(who, mid)); long all = r.CountCoins(); double day = who.DayLeft(r.Day);
        var c = r.MakeChest(who, mid); Assert.NotNull(c); Assert.Equal(0, who.Has(Ware.Plank)); Assert.True(who.DayLeft(r.Day) < day); Assert.Same(c, r.ChestOf(who, mid)); Assert.Contains("already", r.WhyNoChest(who, mid)); Assert.Equal(1, r.Within(c!));
        // In and out, only from beside it, and no coin made or lost by it.
        who.Take(Ware.Bread, 20); var far = new Point(mid.X + 10, mid.Y); Assert.Equal(0, r.PutIn(who, far, Ware.Bread, 20)); Assert.Equal(0, r.MoveCoins(who, far, 100)); Assert.Equal(20, r.PutIn(who, mid, Ware.Bread, 99)); Assert.Equal(0, who.Has(Ware.Bread));
        Assert.Equal(3000, r.MoveCoins(who, mid, 3000)); Assert.Equal(2000, who.Coins); Assert.Equal(3000, c!.Coins); Assert.Equal(all, r.CountCoins()); Assert.Equal(0, r.TakeOut(who, far, Ware.Bread, 5)); Assert.Equal(5, r.TakeOut(who, mid, Ware.Bread, 5)); Assert.Equal(5, r.PutIn(who, mid, Ware.Bread, 5));
        // It holds so much and no more.
        for (int i = 0; i < 40 && who.Take(Ware.Log, 5) > 0 && r.PutIn(who, mid, Ware.Log, 5) == 5; i++) { }
        Assert.InRange(c.Weight, Chest.Holds - 40, Chest.Holds + 1e-6); Assert.True(who.Has(Ware.Log) > 0, "the chest took everything"); who.Spend(Ware.Log, who.Has(Ware.Log)); Assert.False(r.BreakUp(who, mid));
        // Struck down beside it, everything on them falls. Nothing in it does.
        who.Take(Ware.Meat, 2); var spill = r.Fall(who, mid, Falls.Everything, true); Assert.NotNull(spill); Assert.Equal(2000, spill!.Coins); Assert.Equal(0, who.Coins); Assert.Equal(0, who.Has(Ware.Meat)); Assert.Equal(3000, c.Coins); Assert.Equal(20, c.Has(Ware.Bread)); Assert.Equal(all, r.CountCoins());
        // Bread in it goes off as in any larder. Coin does not.
        r.RunDays(4); Assert.InRange(c.Has(Ware.Bread), 1, 19); Assert.Equal(3000, c.Coins); Assert.Equal(-3000, r.MoveCoins(who, mid, -9999)); Assert.Equal(3000, who.Coins);
        // Emptied it comes apart again for all but one of its planks.
        for (int i = 0; i < 200 && Enum.GetValues<Ware>().Any(w => c.Has(w) > 0); i++) foreach (var w in Enum.GetValues<Ware>()) if (c.Has(w) > 0) { r.TakeOut(who, mid, w, 999); who.Spend(w, who.Has(w)); }
        Assert.True(r.BreakUp(who, mid)); Assert.Empty(r.Chests); Assert.Equal(Realm.PlanksForAChest - 1, who.Has(Ware.Plank));
    }

    [Fact]
    public void AChestIsSavedWithTheLand()
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 2 })); var r = frames.Realm; var you = r.Settle(4000); frames.Skip(24 * 200 + 9); var place = r.Places.Where(p => p.Living).OrderByDescending(p => p.People).First(); var patch = Nine(r, you, place);
        r.SetBuilt(you, patch); you.Take(Ware.Plank, Realm.PlanksForAChest); if (you.Has(Ware.Tool) < 1) you.Take(Ware.Tool, 1); you.Take(Ware.Cheese, 7); var c = r.MakeChest(you, patch[4]); Assert.NotNull(c); r.PutIn(you, patch[4], Ware.Cheese, 7); r.MoveCoins(you, patch[4], 1234);
        var land = new Kept { Land = frames, Shown = frames.Next(), Seed = 2, You = you, At = patch[4], Afoot = true }; var again = Keeping.Read(Keeping.Write(land)); var back = Assert.Single(again.Land.Realm.Chests);
        Assert.Same(again.You, back.Keeper); Assert.Equal(1234, back.Coins); Assert.Equal(7, back.Has(Ware.Cheese)); Assert.Equal(c!.At, back.At); Assert.Equal(1, again.Land.Realm.Within(back)); Assert.Equal(r.CountCoins(), again.Land.Realm.CountCoins());
        Assert.Equal(3, again.Land.Realm.TakeOut(again.You!, patch[4], Ware.Cheese, 3));
    }

    [Fact]
    public void WallsAndALockStandBetweenItAndTheNight()
    {
        // What stands in the way is reckoned from what is built round it and what is on it.
        var (r, who, place, at, c) = WithChest(1, walled: true); Assert.Equal(1, r.Within(c)); double walled = r.Hard(c); r.SetBuilt(who, new[] { at }); Assert.Equal(0, r.Within(c)); Assert.Equal(0, r.Hard(c)); Assert.True(walled >= 0.4);
        // Somebody else who is played reaches into an open chest, if they stand at it. Its keeper is told as much as there is to see.
        r.MoveCoins(who, at, 800); var thief = r.Settle(0); Assert.Equal("", r.Rifle(who, at).What); Assert.Null(r.Rifle(thief, new Point(at.X + 20, at.Y)).Of);
        var got = r.Rifle(thief, at); Assert.Same(who, got.Of); Assert.Equal(800, got.Value); Assert.Equal(800, thief.Coins); Assert.Equal(0, c.Coins); Assert.Contains("been through your chest", c.Word);
        // A paper laid in it is there for whoever goes through it, and a will kept in one's own chest still counts.
        who.Take(Ware.Cloth, 1); Assert.True(r.Wills(who, thief).Done); int will = who.Papers[^1].Id; Assert.True(r.LayPaper(c, who, will)); Assert.Empty(who.Papers); Assert.Same(thief, r.HeirOf(who)); Assert.False(r.LiftPaper(c, thief, will)); Assert.True(r.LiftPaper(c, who, will)); Assert.True(r.LayPaper(c, who, will));
        Assert.Contains("paper", r.Rifle(thief, at).What); Assert.Single(thief.Papers); Assert.True(r.LayPaper(null, thief, will) == false);
        // From a keeper who is away only a little goes, and once a day.
        typeof(Settler).GetMethod("Pay", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)!.Invoke(who, new object[] { 1000L }); r.MoveCoins(who, at, 1000); typeof(Settler).GetProperty("LiesAt")!.SetValue(who, (Point?)at); long had = c.Coins;
        Assert.Equal(had / Realm.ShareTaken, r.Rifle(thief, at).Value); Assert.Equal(had - had / Realm.ShareTaken, c.Coins); Assert.True(r.PickedOver(c)); Assert.Equal("", r.Rifle(thief, at).What); Assert.Equal(had - had / Realm.ShareTaken, c.Coins);
    }

    [Fact]
    public void ALockWantsASmithAndKeepsOutWhoeverHasNoTool()
    {
        for (int seed = 1; seed <= 8; seed++)
        {
            var (r, who, place, at, c) = WithChest(seed, walled: false, years: 4); if (r.LockOffer(who, at) is not { } o) continue;
            long all = r.CountCoins(), mine = who.Coins; double open = r.Hard(c); Assert.True(r.FitLock(who, at)); Assert.True(c.Locked); Assert.Equal(mine - o.Price, who.Coins); Assert.Equal(all, r.CountCoins()); Assert.True(r.Hard(c) > open); Assert.Null(r.LockOffer(who, at));
            r.MoveCoins(who, at, 800); var thief = r.Settle(0); thief.Spend(Ware.Tool, thief.Has(Ware.Tool));
            var none = r.Rifle(thief, at); Assert.Equal("", none.What); Assert.Same(who, none.Of); Assert.True(c.Locked); Assert.Equal(800, c.Coins);
            thief.Take(Ware.Tool, 1); double day = thief.DayLeft(r.Day); var got = r.Rifle(thief, at); Assert.Equal(800, got.Value); Assert.False(c.Locked); Assert.True(thief.DayLeft(r.Day) < day); Assert.Equal(800, thief.Coins);
            return;
        }
        Assert.Fail("no smith in eight lands had iron for a lock");
    }

    [Fact]
    public void HungryNeighboursAndRaidersComeForWhatStandsInTheOpen()
    {
        // Whether anybody goes hungry enough in ten years turns on the land: in each land the reckoning holds, and in one of three somebody comes.
        int came = 0; foreach (int seed in new[] { 3, 1, 5 }) { came += ComeFor(seed); if (came > 0) break; }
        Assert.True(came > 0, "nobody ever came for bread standing in the open, in three lands");
    }
    static int ComeFor(int seed)
    {
        // One land, two chests a few steps apart: one in the open, one in the middle of what its keeper built. Bread is kept in both for ten
        // years. No coin is made or lost by any of it, the walled one is the harder to get at, and somebody does come for the open one.
        // How often each is come for is not compared: who knows of a chest and who is caught at it turn on a dozen nights in ten years.
        var (r, who, place, at, shut) = WithChest(seed, true, coins: 200_000); var other = r.Settle(200_000); var free = Nine(r, other, place)[4];
        r.SetBuilt(other, new[] { free }); other.Take(Ware.Plank, Realm.PlanksForAChest); if (other.Has(Ware.Tool) < 1) other.Take(Ware.Tool, 1); var open = r.MakeChest(other, free); Assert.NotNull(open);
        Assert.True(r.Hard(shut) > r.Hard(open!), "walls make a chest no harder to get at"); int toOpen = 0, toShut = 0;
        void Fill(Settler k, Point p, Chest c) { if (c.Has(Ware.Bread) < 30) { k.Take(Ware.Bread, 30); r.PutIn(k, p, Ware.Bread, 30); k.Spend(Ware.Bread, k.Has(Ware.Bread)); } }
        for (int day = 0; day < 10 * World.DaysPerYear; day++)
        {
            if (day % 4 == 0) { Fill(who, at, shut); Fill(other, free, open!); }
            string a = open!.Word, b = shut.Word; r.StepDay(); if (open.Word != a && open.Word.Contains("chest")) toOpen++; if (shut.Word != b && shut.Word.Contains("chest")) toShut++;      // each visit leaves its keeper a word
        }
        Assert.Equal(r.CoinsBrought, r.CountCoins()); Assert.True(r.Thefts >= r.ChestsRifled); Assert.True(toOpen + toShut <= 0 || r.ChestsRifled + r.ChestsSmashed > 0, "a keeper was told of a visit the land does not count");
        return toOpen;
    }

    [Fact]
    public void TheVillageCountsItsRentOutOfTheChest()
    {
        // Coin in a box on ground the village is owed for does not stay there for ever.
        var (r, who, place, at, c) = WithChest(1, walled: true, coins: 3000, rented: true); Assert.True(r.GroundRent(at) > 0, "the chest does not stand on village ground"); Assert.Equal(3000, r.MoveCoins(who, at, 9999)); long chest = place.Treasury;
        for (int day = 0; day < Realm.RentWaits; day++) r.StepDay(); Assert.Equal(3000, c.Coins); Assert.True(r.SteadOf(who)!.Owes > 0); Assert.Equal(0, r.ChestsDistrained);
        for (int day = 0; day < Realm.RentHolds && r.ChestsDistrained == 0; day++) r.StepDay();
        Assert.True(r.ChestsDistrained > 0, "the village never took its due"); Assert.True(c.Coins < 3000); Assert.Contains("counted out", c.Word); Assert.True(r.GroundHeld(who, at) || r.SteadOf(who)!.Owes < r.SteadOf(who)!.Rent * Realm.RentHolds + 1); Assert.Equal(r.CoinsBrought, r.CountCoins());
    }

    /// <summary>A thing a smith makes keeps its maker, the fault in it and whose it is, through a chest and a theft. Nothing shows the fault but use.</summary>
    [Fact]
    public void AForgedThingKeepsItsMakerItsFaultAndItsOwner()
    {
        var (r, who, _, at, _) = WithChest(3, false, 50000);
        foreach (var f in r.Families.Where(f => !f.Gone)) { f.Stock[(int)Ware.Tool] += 5; f.Stock[(int)Ware.Log] += 5; }
        var made = r.Families.SelectMany(f => r.Forges(who, f.Id).Select(x => (f.Id, x))).First(x => x.x.Arm == Arm.Spear);
        Assert.True(r.Forge(who, made.Id, Arm.Spear)); var m = who.MarkOf(Arm.Spear)!; Assert.Same(who, m.Owner); Assert.NotEqual("", m.Maker); Assert.InRange(m.Flaw, 0, 1);
        Assert.Contains(m.Maker, r.LooksOver(who, Arm.Spear)); Assert.Contains("you cannot tell", r.LooksOver(who, Arm.Spear)); Assert.Contains("Nobody remembers", r.LooksOver(who, Arm.Axe));
        // A fault through it wears it three times as fast, and only use shows that.
        m.Flaw = 0; who.Stroke(Gear.Spear); float sound = 100 - who.Condition(Gear.Spear); m.Flaw = 1; float before = who.Condition(Gear.Spear); who.Stroke(Gear.Spear); Assert.Equal(sound * 3, before - who.Condition(Gear.Spear), 3);
        // Laid in the chest it takes its history with it, and a thief who has it out holds what is known as another's.
        Assert.True(r.Stow(who, at, Arm.Spear)); Assert.Null(who.MarkOf(Arm.Spear)); var thief = r.Settle(0); r.Rifle(thief, at);
        Assert.True(thief.Owns(Arm.Spear)); Assert.Same(m, thief.MarkOf(Arm.Spear)); Assert.Contains("not yours", r.LooksOver(thief, Arm.Spear));
    }

    /// <summary>A lock comes with a key, and opens to whoever carries it: not to its keeper without it, and to a thief with it.</summary>
    [Fact]
    public void ALockWorkedOpenQuietlyMayNotGiveAndBreaksNothing()
    {
        for (int seed = 1; seed <= 8; seed++)
        {
            var (r, who, _, at, c) = WithChest(seed, walled: false, coins: 50000, years: 4); if (r.LockOffer(who, at) is null) continue; Assert.True(r.FitLock(who, at)); who.Take(Ware.Log, 2); r.PutIn(who, at, Ware.Log, 2);
            var thief = r.Settle(0); thief.Take(Ware.Bread, 30); thief.Take(Ware.Tool, 1); r.Drink(thief, at); int tries = 0; string got = "";
            // The first tries mostly slip. Each one teaches the hand, and in the end the lock gives with no harm done to it.
            for (int day = 0; day < 40 && got == ""; day++) { got = r.Rifle(thief, at, quiet: true).What; tries++; if (got == "") { Assert.True(c.Locked); r.StepDay(); r.Drink(thief, at); } }
            Assert.NotEqual("", got); Assert.False(c.Locked); Assert.Equal(tries, thief.Pickings); Assert.Equal(0, c.Harm); Assert.Null(c.HarmedBy); return;
        }
        Assert.Fail("no land of the eight would fit a lock");
    }

    [Fact]
    public void ALockOpensToItsKeyAndToNobodyElse()
    {
        for (int seed = 1; seed <= 8; seed++)
        {
            var (r, who, _, at, c) = WithChest(seed, walled: false, coins: 50000, years: 4); if (r.LockOffer(who, at) is null) continue;
            Assert.True(r.FitLock(who, at)); int key = c.Key; Assert.True(key > 0); Assert.True(who.HasKey(key)); Assert.Contains("your chest", r.KeyTo(who, key)); who.Take(Ware.Log, 2); Assert.Equal(1, r.PutIn(who, at, Ware.Log, 1));
            // A smith cuts a second from the first.
            if (r.KeyOffer(who, at) is { } second) { long had = who.Coins; Assert.True(r.CutKey(who, at)); Assert.Equal(had - second.Price, who.Coins); Assert.Equal(2, who.Keys.Count); }
            // Laid in a basket, every key is off them: the chest is shut to its own keeper.
            var by = new Point(at.X + 0.9, at.Y); var basket = r.MakeChest(who, by, Vessel.Basket); Assert.NotNull(basket); foreach (int k in who.Keys.ToArray()) Assert.True(r.LayKey(basket, who, k));
            Assert.False(who.HasKey(key)); Assert.Equal(0, r.PutIn(who, at, Ware.Log, 1)); Assert.Equal(0, r.TakeOut(who, at, Ware.Log, 1));
            // Whoever lifts the key out of the basket walks into the chest with it, tool or no tool, and the lock is whole after.
            r.MoveCoins(basket, who, 0); var thief = r.Settle(0); Assert.Contains("key", r.Rifle(thief, by).What); Assert.True(thief.HasKey(key)); Assert.Equal(0, thief.Has(Ware.Tool));
            Assert.Contains("logs", r.Rifle(thief, at).What); Assert.True(c.Locked);
            // The keeper breaks their own lock, and the chest is theirs to use again.
            if (who.Has(Ware.Tool) < 1) who.Take(Ware.Tool, 1); Assert.Null(r.WhyNotBreakLock(who, at)); Assert.True(r.BreakLock(who, at)); Assert.False(c.Locked); Assert.Equal(1, r.PutIn(who, at, Ware.Log, 1));
            return;
        }
        throw new Xunit.Sdk.XunitException("no smith with iron for a lock in eight lands");
    }
}
