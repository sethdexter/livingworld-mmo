using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>Beds let by the night: travellers take them where a market is held, if the price is right, somebody opens the door, and in winter a fire burns.</summary>
public class Guests
{
    static readonly (Point A, Point B)[] None = Array.Empty<(Point, Point)>();
    static Point[] Nine(Realm r, Settler who, Settlement place)
    {
        for (int i = 0; i < 900; i++)
        {
            var p = new Point(place.Centre.X + (10 + i * 0.2) * Math.Cos(i * 2.4), place.Centre.Y + (10 + i * 0.2) * Math.Sin(i * 2.4));
            var all = Enumerable.Range(0, 9).Select(k => new Point(Math.Round(p.X / 2) * 2 + 1 + 2 * (k % 3), Math.Round(p.Y / 2) * 2 + 1 + 2 * (k / 3))).ToArray();
            if (all.All(c => r.WhyNotBuild(who, c) == null) && r.WouldBeInTheWay(who, all) == null) return all;
        }
        throw new Xunit.Sdk.XunitException("no room for nine squares");
    }
    /// <summary>
    /// A land eight years old on a day of that season, and somebody with four beds on nine squares in its biggest market village: three let, one their own.
    /// Seed 2, where travellers come often enough to see them within weeks.
    /// </summary>
    static (Realm R, Settler Who, Settlement Place, Point[] Patch, Hostel H) Inn(int season = 0)
    {
        var r = new Realm(new RealmOptions { Seed = 2 }); r.RunDays(8 * World.DaysPerYear + season * 30 + 1); var who = r.Settle(5000);
        var place = r.Places.Where(p => p.Living && p.Market.Seat == p.Id).OrderByDescending(p => p.People).First(); var patch = Nine(r, who, place); r.SetBuilt(who, patch, None);
        who.Take(Ware.Plank, 4 * Realm.PlanksForABed); who.Take(Ware.Cloth, 4); if (who.Has(Ware.Hammer) < 1) who.Take(Ware.Hammer, 1);
        foreach (int k in new[] { 0, 2, 6, 8 }) { Assert.NotNull(r.MakeBed(who, patch[k])); if (k != 8) Assert.True(r.LetBed(who, patch[k], true)); }
        var h = r.HostelAt(who, patch[0]); Assert.NotNull(h); Assert.Equal(3, r.BedsLet(h!)); return (r, who, place, patch, h!);
    }
    static void Days(Realm r, Settler who, Point at, int days, Func<bool>? until = null, int logs = 0) { for (int d = 0; d < days && until?.Invoke() != true; d++) { if (who.Has(Ware.Bread) < 3) who.Take(Ware.Bread, 10); if (who.Has(Ware.Log) < logs) who.Take(Ware.Log, logs - who.Has(Ware.Log)); r.Drink(who, at); r.StepDay(); } }

    [Fact]
    public void LoggingOutRespectsTheGuestWhoHasTheBedTonight()
    {
        var r = new Realm(new RealmOptions { Seed = 2 });
        var owner = r.Settle(5000); var guest = r.Settle(100);
        var village = r.Places.First(s => s.Living && s.Market.Seat == s.Id);
        var patch = Nine(r, owner, village); r.SetBuilt(owner, patch, None);
        owner.Take(Ware.Hammer, 1); owner.Take(Ware.Plank, Realm.PlanksForABed); owner.Take(Ware.Cloth, Realm.ClothForABed);
        var at = patch[0]; var bed = r.MakeBed(owner, at)!;
        Assert.NotNull(bed);
        Assert.True(r.Lend(owner, at, true)); Assert.True(r.TakeLentBed(guest, at));
        Assert.False(r.WouldLie(owner, at).Abed);
        Assert.Equal(at, r.LieDown(owner, at, 0)); Assert.False(owner.LiesAtHome);
        Assert.Equal(bed.Foot, r.LieDown(guest, at, 0)); Assert.True(guest.LiesAtHome);
    }

    [Fact]
    public void TravellersTakeALetBedIfThePriceIsRightAndSomebodyOpensTheDoor()
    {
        var (r, who, place, patch, h) = Inn(); int usual = h.Asks; Assert.InRange(usual, 1, 500); Assert.Same(h, r.HostelAt(who, patch[2])); Assert.Null(r.WhyNotLet(who, patch[8])); Assert.NotNull(r.WhyNotLet(who, new Point(patch[4].X + 20, patch[4].Y)));
        // The keeper at home: guests come within weeks, their coin lies in the box, and the keeper sleeps in the bed they kept.
        Days(r, who, patch[4], 60, () => h.Guests >= 3); Assert.True(h.Guests >= 3, $"{h.Guests} guests in 60 days at {usual} a night"); Assert.True(h.Till > 0); Assert.Contains("slept under your roof", h.Word);
        Assert.Equal(Night.Home, who.Slept); Assert.Equal(patch[8], r.SleepsAt(who)!.At); Assert.Equal(r.CoinsBrought, r.CountCoins());
        // Out of the box only at one of their beds, and nobody else's hand in it.
        long till = h.Till, purse = who.Coins; Assert.Equal(0, r.MoveTakings(who, new Point(patch[0].X + 20, patch[0].Y), -till)); Assert.Equal(0, r.MoveTakings(r.Settle(0), patch[0], -till));
        Assert.Equal(-till, r.MoveTakings(who, patch[0], -till * 5)); Assert.Equal(purse + till, who.Coins); Assert.Equal(0, h.Till);
        // At ten times what a bed goes for, nobody comes.
        Assert.Equal(usual * 10, r.SetBedPrice(who, patch[0], usual * 10)); Days(r, who, patch[4], 1); int came = h.Guests; Days(r, who, patch[4], 30); Assert.Equal(came, h.Guests); Assert.Equal(0, h.Till); r.SetBedPrice(who, patch[0], usual);
        // The keeper away and nobody hired: the door stays shut. Travellers go elsewhere.
        var away = new Point(patch[4].X + 800, patch[4].Y); Days(r, who, away, 3); came = h.Guests; Assert.False(r.DoorKept(h)); Days(r, who, away, 30); Assert.Equal(came, h.Guests);
        // Somebody of the village keeps the house for a day's pay out of the box, and guests come again. With the box empty they go home.
        Days(r, who, patch[0], 1); Assert.True(r.HireHost(who, patch[0])); Assert.InRange(h.Wage, 1, 2000); Assert.False(r.HireHost(who, patch[0])); int wage = h.Wage; long put = Math.Min(who.Coins, wage * 70L); Assert.Equal(put, r.MoveTakings(who, patch[0], put));
        Days(r, who, away, 60, () => h.Guests > came); Assert.True(r.DoorKept(h)); Assert.True(h.Guests > came, "no guest in 60 days with a host"); Assert.True(h.Host >= 0); Assert.Equal(r.CoinsBrought, r.CountCoins());
        Days(r, who, patch[0], 1); r.MoveTakings(who, patch[0], -h.Till); Days(r, who, away, 2); Assert.Equal(-1, h.Host); Assert.Contains("gone home", h.Word);
        // A bed taken back is the keeper's again; with none let and the box empty the letting is over.
        Days(r, who, patch[0], 1); foreach (int k in new[] { 0, 2, 6 }) Assert.True(r.LetBed(who, patch[k], false)); r.MoveTakings(who, patch[0], -h.Till); Days(r, who, patch[0], 1); Assert.Empty(r.Hostels); Assert.Equal(r.CoinsBrought, r.CountCoins());
    }

    [Fact]
    public void InWinterALetBedWantsAFireAndItsLogsByIt()
    {
        var (r, who, place, patch, h) = Inn(3); Assert.Equal(3, r.Season); who.Spend(Ware.Log, who.Has(Ware.Log));
        // No logs by the beds: none is fit for a guest, and none comes.
        Assert.Equal(0, r.BedsFit(h)); Days(r, who, patch[4], 5); Assert.Equal(0, h.Guests);
        // A chest of logs in the middle: one fire does for all three, and it burns on nights somebody came.
        who.Take(Ware.Plank, Realm.PlanksForAChest); r.Drink(who, patch[4]); var chest = r.MakeChest(who, patch[4]); Assert.NotNull(chest); who.Take(Ware.Log, 5); Assert.Equal(5, r.PutIn(who, patch[4], Ware.Log, 5));
        Assert.Equal(3, r.BedsFit(h)); int need = r.LogsANight(r.BedOf(who, patch[0])!); Assert.Equal(Realm.FireLogs, need);
        // The keeper at home with logs of their own: their fire does for the guests' beds round it, and the chest is not touched.
        // (Winter is thirty days and the village's own inns are open too, so the beds go for half the usual while this is tried.)
        r.SetBedPrice(who, patch[0], Math.Max(1, h.Asks / 2)); Days(r, who, patch[4], 30, () => h.Guests > 0 || r.Season != 3, logs: need); Assert.True(h.Guests > 0, $"no guest by day {r.Day % World.DaysPerYear} of the year, winter {(r.Season == 3 ? "not yet" : "")} over"); Assert.Equal(Night.Home, who.Slept); Assert.Equal(5, chest!.Has(Ware.Log)); Assert.DoesNotContain("on the fire", h.Word);
        // The keeper away and a host in the house: the guests' fire burns the logs laid by, on nights somebody came and on no others.
        Assert.True(r.HireHost(who, patch[0])); r.MoveTakings(who, patch[0], h.Wage * 40L); var away = new Point(patch[4].X + 800, patch[4].Y); int came = h.Guests; Days(r, who, away, 1, logs: need);
        Days(r, who, away, 30, () => h.Guests > came || r.Season != 3, logs: need); Assert.True(h.Guests > came, $"no guest with a host by day {r.Day % World.DaysPerYear} of the year, winter {(r.Season == 3 ? "not yet" : "")} over"); Assert.Equal(5 - need, chest.Has(Ware.Log)); Assert.Contains("on the fire", h.Word);
        // Two logs left do not make a fire: the beds are not fit again until more are laid by.
        Assert.Equal(0, r.BedsFit(h)); Assert.Equal(r.CoinsBrought, r.CountCoins());
        // Nor would somebody who walks in take one: with the host at the door it is the cold that keeps them out.
        var walker = r.Settle(500); var cold = r.LetBedAt(walker, patch[0]); Assert.NotNull(cold); Assert.Contains("logs", cold!.Value.Why); Assert.False(r.TakeLetBed(walker, patch[0], h.Asks)); Assert.Equal(500, walker.Coins);
        // Saved and read again, the letting is as it was.
        var back = Keeping.Read(Keeping.Write(new Kept { Land = new RealmFrames(r), You = who })); var br = back.Land.Realm; var hb = Assert.Single(br.Hostels); Assert.Same(back.You, hb.Keeper); Assert.Equal(h.Asks, hb.Asks); Assert.Equal(h.Till, hb.Till);
        Assert.Equal(h.Guests, hb.Guests); Assert.Equal(3, br.BedsLet(hb)); Assert.Equal(h.Word, hb.Word); Assert.Equal(r.CountCoins(), br.CountCoins());
    }

    [Fact]
    public void ALentBedCostsAFriendNothingAndTheKeeperSleepsInAnother()
    {
        var (r, who, _, patch, h) = Inn(3); who.Spend(Ware.Log, who.Has(Ware.Log)); foreach (int k in new[] { 0, 2 }) Assert.True(r.LetBed(who, patch[k], false)); var bed = r.BedOf(who, patch[0])!; var friend = r.Settle(100); var other = r.Settle(100);
        foreach (var x in new[] { who, friend, other }) x.Take(Ware.Bread, 8); r.Drink(who, patch[4]); r.StepDay(); who.Take(Ware.Plank, Realm.PlanksForAChest); r.Drink(who, patch[4]); var chest = r.MakeChest(who, patch[4])!; int need = r.LogsANight(bed);
        void Night(Point at) { r.Drink(who, patch[0]); r.Drink(friend, at); r.StepDay(); }
        // Not lent, or let to travellers, there is none to borrow; its keeper cannot borrow it either.
        Assert.Null(r.LentBedAt(friend, patch[0])); Assert.False(r.TakeLentBed(friend, patch[0])); Assert.True(r.Lend(who, patch[0], true)); Assert.False(r.Lend(friend, patch[0], true)); Assert.Null(r.LentBedAt(who, patch[0])); Assert.Same(bed, r.LentBedAt(friend, patch[0]));
        // Taken, nobody else has it, and its keeper lies in the other one. No logs: the cold gets in.
        Assert.True(r.TakeLentBed(friend, patch[0])); Assert.False(r.TakeLentBed(other, patch[0])); Assert.False(r.TakeLentBed(friend, patch[0])); Assert.Same(friend, r.LentTonight(bed)); Assert.NotSame(bed, r.SleepsAt(who));
        Night(patch[0]); Assert.Equal(LivingWorld.Sim.Night.Cold, friend.Slept); Assert.Contains("no fire", friend.NightWord); Assert.Null(r.LentTonight(bed)); Assert.Same(bed, r.SleepsAt(who)); Assert.Equal(100, friend.Coins);
        // Logs in the chest by it feed the fire, once for the friend; the keeper brings their own.
        friend.Restore(50); who.Take(Ware.Log, need); r.PutIn(who, patch[4], Ware.Log, need); who.Take(Ware.Log, need); Assert.True(r.TakeLentBed(friend, patch[0])); int hurt = friend.Health; Night(patch[0]);
        Assert.Equal(LivingWorld.Sim.Night.Home, friend.Slept); Assert.True(friend.Health > hurt); Assert.Equal(LivingWorld.Sim.Night.Home, who.Slept); Assert.True(chest.Has(Ware.Log) + who.Has(Ware.Log) < 2 * need);
        // Far off when night comes, the friend does not sleep in it, and it is free again.
        Assert.True(r.TakeLentBed(friend, patch[0])); Night(new(patch[0].X + 400, patch[0].Y)); Assert.DoesNotContain("friend", friend.Slept == LivingWorld.Sim.Night.Home ? friend.NightWord : ""); Assert.NotEqual(LivingWorld.Sim.Night.Home, friend.Slept); Assert.Null(r.LentTonight(bed));
        // Saved and read again it is still lent. Lent no more, there is none to borrow. No coin has moved.
        Assert.True(r.TakeLentBed(friend, patch[0])); var back = Keeping.Read(Keeping.Write(new Kept { Land = new RealmFrames(r), You = who })).Land.Realm; var bb = back.OwnBeds.First(b => b.Id == bed.Id); Assert.True(bb.Shared); Assert.NotNull(back.LentTonight(bb));
        Assert.True(r.Lend(who, patch[0], false)); Assert.Null(r.LentBedAt(friend, patch[0])); Assert.Equal(100, friend.Coins); Assert.Equal(r.CoinsBrought, r.CountCoins()); Assert.NotNull(h);
    }

    [Fact]
    public void SomebodyWhoWalksInPaysForTheNightAndSleepsThere()
    {
        var (r, who, place, patch, h) = Inn(); var guest = r.Settle(50_000); var other = r.Settle(50_000); guest.Take(Ware.Bread, 20);
        // Ten times what travellers would give, so that none of them takes a bed in between and every night here is the guest's own.
        int price = r.SetBedPrice(who, patch[0], h.Asks * 10); long dues = (long)(price * place.Dues);
        // Nothing to be had away from a let bed, at one's own, or with nobody at the door.
        Assert.Null(r.LetBedAt(guest, new Point(patch[0].X + 20, patch[0].Y))); Assert.Null(r.LetBedAt(who, patch[0])); Assert.Null(r.LetBedAt(guest, patch[8]));
        Assert.Contains("Nobody is here", r.LetBedAt(guest, patch[0])!.Value.Why); Assert.False(r.TakeLetBed(guest, patch[0], price)); r.Drink(who, patch[4]);
        // The keeper about: the bed can be had at the price shown and at no other. The coin goes into the box, less the village's dues.
        var o = r.LetBedAt(guest, patch[0]); Assert.NotNull(o); Assert.True(o!.Value.Free); Assert.Equal(price, o.Value.Price); Assert.Same(h, o.Value.Hostel); long till = h.Till, chest = place.Treasury;
        Assert.False(r.TakeLetBed(guest, patch[0], price + 1)); Assert.Equal(50_000, guest.Coins); Assert.True(r.TakeLetBed(guest, patch[0], price)); Assert.Equal(50_000 - price, guest.Coins); Assert.Equal(till + price - dues, h.Till); Assert.Equal(chest + dues, place.Treasury);
        Assert.Same(guest, r.BedOf(who, patch[0])!.Guest); Assert.Equal(r.CoinsBrought, r.CountCoins());
        // One bed a night each, and one guest a bed.
        Assert.Contains("yours", r.LetBedAt(guest, patch[0])!.Value.Why); Assert.Contains("already", r.LetBedAt(guest, patch[2])!.Value.Why); Assert.Contains("Somebody has paid", r.LetBedAt(other, patch[0])!.Value.Why); Assert.False(r.TakeLetBed(other, patch[0], price));
        // Night finds them by it: a bed like any other, and the keeper reads of a guest as of any traveller.
        guest.Restore(50); int before = h.Guests; r.Drink(guest, patch[0]); Days(r, who, patch[4], 1); Assert.Equal(Night.Bed, guest.Slept); Assert.Equal(75, guest.Health); Assert.Equal(h.Id, guest.SleptUnder); Assert.Contains("paid for", guest.NightWord);
        Assert.Equal(before + 1, h.Guests); Assert.Equal(1, h.LastNight); Assert.Contains("slept under your roof", h.Word); Assert.Null(r.BedOf(who, patch[0])!.Guest); Assert.True(r.LetBedAt(guest, patch[0])!.Value.Free);
        // Paid for, and the keeper takes the bed back that evening: the guest has their coin again, dues and all. The bed gone, there is nothing to take.
        long had = guest.Coins; till = h.Till; chest = place.Treasury; Assert.True(r.TakeLetBed(guest, patch[0], price)); Assert.True(r.LetBed(who, patch[0], false)); Assert.Equal(had, guest.Coins); Assert.Equal(till, h.Till); Assert.Equal(chest, place.Treasury);
        Assert.Null(r.LetBedAt(guest, patch[0])); Assert.Equal(r.CoinsBrought, r.CountCoins());
        // With the box emptied the keeper makes it good out of their own purse; the bed taken apart, the same.
        dues = (long)(price * place.Dues); Assert.True(r.TakeLetBed(guest, patch[2], price)); r.MoveTakings(who, patch[2], -h.Till); long purse = who.Coins; Assert.True(r.BreakUpBed(who, patch[2])); Assert.Equal(had, guest.Coins); Assert.Equal(purse - (price - dues), who.Coins); Assert.Equal(r.CoinsBrought, r.CountCoins());
        // Paid for and slept elsewhere: the coin is the keeper's, and the night is whatever it was out there.
        Assert.True(r.TakeLetBed(guest, patch[6], price)); r.Drink(guest, new Point(patch[6].X + 300, patch[6].Y)); Days(r, who, patch[4], 1); Assert.NotEqual(Night.Bed, guest.Slept); Assert.Equal(-1, guest.SleptUnder); Assert.Equal(had - price, guest.Coins);
        // Away from the game after paying: they are taken to have slept there.
        Assert.True(r.TakeLetBed(guest, patch[6], price)); guest.Lodges = true; before = h.Guests; Days(r, who, patch[4], 1); Assert.Equal(h.Id, guest.SleptUnder); Assert.Equal(before + 1, h.Guests); Assert.Equal(r.CoinsBrought, r.CountCoins());
        // Saved between paying and the night, the bed is still theirs.
        guest.Lodges = false; r.Drink(guest, patch[6]); Assert.True(r.TakeLetBed(guest, patch[6], price)); var back = Keeping.Read(Keeping.Write(new Kept { Land = new RealmFrames(r), You = guest })); var br = back.Land.Realm;
        var taken = Assert.Single(br.OwnBeds, b => b.Guest != null); Assert.Same(back.You, taken.Guest); Assert.Equal(price, taken.GuestPaid); br.StepDay(); Assert.Equal(Night.Bed, back.You!.Slept);
    }

    [Fact]
    public void ALetBedIsAsMuchLodgingAsItsRoomShelters()
    {
        var (r, who, place, patch, h) = Inn(); static IEnumerable<Point> Round(Point p) => new[] { new Point(p.X + 2, p.Y), new Point(p.X - 2, p.Y), new Point(p.X, p.Y + 2), new Point(p.X, p.Y - 2) };
        var walls = patch.SelectMany(p => Round(p).Where(q => !patch.Contains(q)).Select(q => (p, q))).ToArray(); var beds = r.OwnBeds.Where(b => b.Let).ToList(); Assert.Equal(3, beds.Count);
        // Nobody has said what is roofed: three beds are three nights' lodging, as they always were.
        Days(r, who, patch[4], 1); Assert.Equal(3, h.Offered); Assert.Equal(3, h.Lodging); Assert.All(beds, b => Assert.Equal(1, r.Shelters(b)));
        // Bare floors and the land told that nothing is over them: no lodging at all, and nobody comes however long the door is kept.
        // (Whoever paid at that morning's market still sleeps there that night: they are counted the day after, before the twenty days.)
        r.SetBuilt(who, patch, None, null, Array.Empty<Point>()); Assert.All(beds, b => Assert.Equal(0, r.Shelters(b))); Days(r, who, patch[4], 1); int came = h.Guests; long till = h.Till; Days(r, who, patch[4], 20); Assert.Equal(0, h.Lodging); Assert.Equal(0, h.Offered); Assert.Equal(came, h.Guests); Assert.Equal(till, h.Till);
        // Walls all round the nine squares and still no roof: twelve sides of twenty-one. Three beds come to twelve sevenths of a night, and the box never takes more than that in a day.
        r.SetBuilt(who, patch, walls, null, Array.Empty<Point>()); Assert.All(beds, b => Assert.Equal(12 / 21.0, r.Shelters(b), 9)); Days(r, who, patch[4], 1); Assert.Equal(3, h.Offered); Assert.Equal(3 * 12 / 21.0, h.Lodging, 5);
        for (int d = 0; d < 30; d++) { Days(r, who, patch[4], 1); Assert.True(h.TookToday <= Math.Ceiling(h.Lodging * h.Asks), $"{h.TookToday} coins for {h.Lodging:0.##} nights at {h.Asks}"); Assert.InRange(h.LastNight, 0, 3); }
        // Roofed over, every bed is a whole night again.
        r.SetBuilt(who, patch, walls, null, patch); Assert.All(beds, b => Assert.Equal(1, r.Shelters(b), 9)); Days(r, who, patch[4], 1); Assert.Equal(3, h.Lodging); Assert.Equal(r.CoinsBrought, r.CountCoins());
    }
}
