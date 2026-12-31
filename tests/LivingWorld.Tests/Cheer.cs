using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>A bar in a house of one's own: what it takes, and cheer served over it out of ale laid by, to whoever in the village wants an evening out.</summary>
public class Cheer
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
    static void Days(Realm r, Settler who, Point at, int days, Func<bool>? until = null) { for (int d = 0; d < days && until?.Invoke() != true; d++) { if (who.Has(Ware.Bread) < 3) who.Take(Ware.Bread, 10); r.Drink(who, at); r.StepDay(); } }
    /// <summary>A land eight years old (seed 1), and somebody with nine squares of their own in its biggest market village, a tool, and what a bar takes.</summary>
    static (Realm R, Settler Who, Settlement Place, Point[] Patch) House()
    {
        var r = new Realm(new RealmOptions { Seed = 1 }); r.RunDays(8 * World.DaysPerYear + 1); var who = r.Settle(5000); var place = r.Places.Where(p => p.Living && p.Market.Seat == p.Id).OrderByDescending(p => p.People).First();
        var patch = Nine(r, who, place); r.SetBuilt(who, patch, None); who.Take(Ware.Plank, Realm.PlanksForABar); who.Take(Ware.Pot, Realm.PotsForABar); if (who.Has(Ware.Hammer) < 1) who.Take(Ware.Hammer, 1); return (r, who, place, patch);
    }

    [Fact]
    public void ABarTakesAnInnkeepersKitAndDaysOfWorkAndServesOutOfAleLaidBy()
    {
        var (r, who, place, patch) = House(); var at = patch[4]; Assert.Equal(14, Realm.PlanksForABar); Assert.Equal(8, Realm.PotsForABar); Assert.Equal(3, Realm.BarDays);
        // Planks, pots, a tool, a floor of one's own. Then days of work before anything is served over it.
        who.Spend(Ware.Pot, 1); Assert.Contains("pots", r.WhyNoBar(who, at)); Assert.Null(r.MakeBar(who, at)); who.Take(Ware.Pot, 1); Assert.Contains("floor of your own", r.WhyNoBar(who, new Point(at.X + 40, at.Y))); Assert.Null(r.WhyNoBar(who, at));
        const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance; typeof(Settler).GetField("WorkedOn", any)!.SetValue(who, r.Day); typeof(Settler).GetField("Worked", any)!.SetValue(who, Settler.ADay - 1);
        var bar = r.MakeBar(who, at); Assert.NotNull(bar); Assert.Equal(0, who.Has(Ware.Plank)); Assert.Equal(0, who.Has(Ware.Pot)); Assert.False(bar!.Ready); Assert.InRange(bar.Done, 0.5, 1); Assert.True(who.DayLeft(r.Day) < 0.05);
        Assert.Contains("already", r.WhyNoBar(who, at)); Assert.False(r.ServeCheer(who, at, true)); Assert.Empty(r.Hostels); Assert.Equal(bar.Done, 3 - r.WorkOnBar(who, at), 6);      // no more of today to give
        for (int d = 0; d < 6 && !bar.Ready; d++) { Days(r, who, at, 1); r.WorkOnBar(who, at); } Assert.True(bar.Ready); Assert.Equal(0, r.WorkOnBar(who, at));
        // Served: it asks what an evening's cheer goes for there. With no ale laid by there is nothing to serve.
        Assert.True(r.ServeCheer(who, at, true)); var h = r.HostelAt(who, at); Assert.NotNull(h); Assert.Equal(r.CheerGoesFor(place), h!.CheerAsks); { var inns = r.CheerAsked(place); if (inns.Count > 0) Assert.InRange(h.CheerAsks, inns[0], inns[^1]); } Assert.Equal(0, r.CheerToServe(h)); Days(r, who, at, 5); Assert.Equal(0, h.Served);
        // Ale in a chest by the bar: people come, the ale goes down by what an innkeeper's would, and their coin lies in the box.
        // How many come turns on the land (how many innkeepers it has, who has coin to spare); that some do is the bar's doing.
        who.Take(Ware.Plank, Realm.PlanksForAChest); r.Drink(who, patch[5]); Days(r, who, patch[5], 1); Assert.NotNull(r.MakeChest(who, patch[5])); who.Take(Ware.Ale, 60); Assert.Equal(60, r.PutIn(who, patch[5], Ware.Ale, 60)); Assert.Equal(60, r.AleBy(bar));
        Assert.Equal(Realm.CheerADay, r.CheerToServe(h));
        // Where the village's own inns have ale and ask less, nobody comes at the first price: a keeper who sees an empty house asks less, as theirs do.
        for (int week = 0; week < 6 && h.Served < 2; week++) { Days(r, who, at, 10, () => h.Served >= 2); if (h.Served < 2) r.SetCheerPrice(who, at, Math.Max(1, Math.Min(h.CheerAsks * 3 / 4, r.CheerGoesFor(place) - 1))); }
        Assert.True(h.Served >= 2, $"{h.Served:0.0} evenings' cheer served in 60 days at {h.CheerAsks}"); Assert.True(h.Till > 0); Assert.Contains("Your bar served", h.Word);
        Assert.Equal(60 - h.AleDrawn, r.AleBy(bar)); Assert.InRange(h.AleDrawn, (int)Math.Floor(h.Served * Realm.AleInCheer) - 1, (int)Math.Ceiling(h.Served * Realm.AleInCheer)); Assert.Equal(r.CoinsBrought, r.CountCoins());
        // At ten times the going price nobody comes; nor with the keeper away and nobody hired; with a host they come again.
        int usual = h.CheerAsks; Assert.Equal(usual * 10, r.SetCheerPrice(who, at, usual * 10)); Days(r, who, at, 1); double served = h.Served; Days(r, who, at, 15); Assert.Equal(served, h.Served);
        // The keeper is told what anybody there could tell them: what an evening goes for, or that few go out at all.
        if (r.CheerToServe(h) >= 1) { Assert.StartsWith("Nobody came to your bar.", h.Word); Assert.True(h.Word.Contains($"you ask {usual * 10}") || h.Word.Contains("Hardly anybody"), h.Word); if (r.CheerAsked(place) is { Count: > 0 } inns && !h.Word.Contains("Hardly anybody")) Assert.Contains("round", h.Word.Split(" ask")[0]); }
        r.SetCheerPrice(who, at, usual);
        var away = new Point(at.X + 800, at.Y); Days(r, who, away, 3); served = h.Served; Assert.False(r.DoorKept(h)); Days(r, who, away, 15); Assert.Equal(served, h.Served);
        // What the inns ask moves in the weeks between, and a bar asking a coin over the cheapest may get nobody. At half of that the bar is the cheapest, so that whether anybody comes turns on the host alone.
        Days(r, who, at, 1); r.SetCheerPrice(who, at, Math.Max(1, r.CheerAsked(place).DefaultIfEmpty(r.CheerGoesFor(place)).First() / 2)); r.MoveTakings(who, at, -h.Till); Assert.True(r.HireHost(who, at)); long put = Math.Min(who.Coins, h.Wage * 40L); r.MoveTakings(who, at, put); served = h.Served; Days(r, who, away, 40, () => h.Served > served + 1);
        Assert.True(h.Served > served + 1, $"{h.Served - served:0.0} evenings served in 40 days with a host at {place.Name} ({place.People} people): asks {h.CheerAsks}, goes for {r.CheerGoesFor(place)}, ale by {r.AleBy(bar)}, host {h.Host}, till {h.Till}, wage {h.Wage}, season {r.Season}, said \"{h.Word}\""); Assert.True(h.Host >= 0); Assert.Equal(r.CoinsBrought, r.CountCoins());
        // Saved and read again it is as it was. Taken down, the pots come back and the serving is over.
        var back = Keeping.Read(Keeping.Write(new Kept { Land = new RealmFrames(r), You = who })); var br = back.Land.Realm; var bb = Assert.Single(br.Bars); Assert.True(bb.Ready && bb.Serves); Assert.Equal(h.Served, Assert.Single(br.Hostels).Served); Assert.Equal(r.AleBy(bar), br.AleBy(bb));
        Days(r, who, at, 1); Assert.True(r.BreakUpBar(who, at)); Assert.Equal(Realm.PotsForABar, who.Has(Ware.Pot)); Assert.Equal(Realm.PlanksForABar - 2, who.Has(Ware.Plank)); Assert.Empty(r.Bars); Assert.Equal(0, r.CheerToServe(h));
    }
    [Fact]
    public void TheWantOfCheerGrowsByTheDayAndAnEveningAtSomebodysBarOrAnInnStillsIt()
    {
        var (r, who, place, patch) = House(); var at = patch[4]; var bar = r.MakeBar(who, at)!; for (int d = 0; d < 6 && !bar.Ready; d++) { Days(r, who, at, 1); r.WorkOnBar(who, at); } Assert.True(bar.Ready);
        who.Take(Ware.Plank, Realm.PlanksForAChest); Days(r, who, patch[5], 1); Assert.NotNull(r.MakeChest(who, patch[5])); who.Take(Ware.Ale, 60); r.PutIn(who, patch[5], Ware.Ale, 60); Assert.True(r.ServeCheer(who, at, true)); var h = r.HostelAt(who, at)!;
        // A hundred times the going price, which no villager gives however long they have gone without and whatever cheer comes to be worth in these weeks: every evening served is the guest's.
        int price = r.SetCheerPrice(who, at, Math.Clamp(h.CheerAsks * 100, 1000, 10_000));
        // Somebody whose days are told to the land comes to want an evening's cheer as a villager of a middling nature does; whoever nobody plays looks after themselves.
        var guest = r.Settle(50_000); var idle = r.Settle(0); guest.Lodges = false; Assert.Equal(0, guest.CheerDue); Assert.Equal(1, Realm.Heart(guest));
        void Both(int days) { for (int d = 0; d < days; d++) { if (guest.Has(Ware.Bread) < 3) guest.Take(Ware.Bread, 10); r.Drink(guest, at); Days(r, who, at, 1); } }
        Both(5); Assert.Equal(5 * Realm.CheerWantedADay, guest.CheerDue, 6); Assert.Equal(0, idle.CheerDue); Assert.Equal(1, Realm.Heart(guest)); Assert.Equal(0, h.Served);
        // Past one it is felt: work goes heavier, a tenth at the most, when the want has stopped growing.
        Both(10); Assert.True(guest.CheerDue > 1); Assert.InRange(Realm.Heart(guest), 0.98, 0.9999); Both(30); Assert.Equal(Realm.CheerDueAtMost, guest.CheerDue, 6); Assert.Equal(0.9, Realm.Heart(guest), 6);
        // At somebody's bar: the price shown and no other. The coin goes into the box less the village's dues; one evening a day, and the want is one less.
        Assert.Null(r.CheerAt(who, at)?.Bar); var o = r.CheerAt(guest, at); Assert.NotNull(o); Assert.True(o!.Value.Free); Assert.Same(bar, o.Value.Bar); Assert.Same(h, o.Value.Hostel); Assert.Equal(price, o.Value.Price); long till = h.Till, chest = place.Treasury, dues = (long)(price * place.Dues);
        Assert.False(r.TakeCheer(guest, at, price + 1)); Assert.False(r.TakeCheer(guest, new Point(at.X + 500, at.Y), price)); Assert.True(r.TakeCheer(guest, at, price)); Assert.Equal(50_000 - price, guest.Coins); Assert.Equal(till + price - dues, h.Till); Assert.Equal(chest + dues, place.Treasury);
        Assert.Equal(Realm.CheerDueAtMost - 1, guest.CheerDue, 6); Assert.Equal(0.95, Realm.Heart(guest), 6); Assert.Equal(r.Day, guest.CheeredOn); Assert.Null(r.CheerAt(guest, at)!.Value.Why);     // a second mug the same day is theirs for the asking Assert.False(r.TakeCheer(guest, at, price)); Assert.Equal(r.CoinsBrought, r.CountCoins());
        // The keeper reads of it the day after, and the ale goes down by an innkeeper's measure: three mugs in four evenings.
        Both(1); Assert.Equal(1, h.Served, 6); Assert.Contains("Your bar served 1 evening's cheer", h.Word); Assert.Equal(0, h.AleDrawn); Assert.True(r.TakeCheer(guest, at, price)); Both(1); Assert.Equal(2, h.Served, 6); Assert.Equal(1, h.AleDrawn); Assert.Equal(59, r.AleBy(bar));
        // Saved between sitting down and the reckoning, the evening is not lost.
        Assert.True(r.TakeCheer(guest, at, price)); var back = Keeping.Read(Keeping.Write(new Kept { Land = new RealmFrames(r), You = guest })); var br = back.Land.Realm; Assert.Equal(guest.CheerDue, back.You.CheerDue, 6); Assert.Equal(guest.CheeredOn, back.You.CheeredOn); br.StepDay(); Assert.Equal(3, Assert.Single(br.Hostels).Served, 6);
        // Not served, no ale, or nobody at the door: nothing to be had, and why.
        Both(1); Assert.True(r.ServeCheer(who, at, false)); Assert.Contains("Nothing is served", r.CheerAt(guest, at)!.Value.Why); r.ServeCheer(who, at, true); Assert.True(r.CheerAt(guest, at)!.Value.Free);
        int took = r.TakeOut(who, patch[5], Ware.Ale, 100); Assert.True(took > 50); Assert.Contains("ale has run out", r.CheerAt(guest, at)!.Value.Why); Assert.False(r.TakeCheer(guest, at, price)); r.PutIn(who, patch[5], Ware.Ale, took);
        var away = new Point(at.X + 800, at.Y); for (int d = 0; d < 3; d++) { r.Drink(guest, at); Days(r, who, away, 1); } Assert.Contains("Nobody is here", r.CheerAt(guest, at)!.Value.Why); Assert.False(r.TakeCheer(guest, at, price));
        // At a village innkeeper's: their own price, their ale, their purse.
        foreach (var s in r.Places.Where(p => p.Living)) foreach (int i in s.Families)
        {
            var f = r.Families[i]; if (f.Gone || r.CheerAt(guest, r.HomeOf(f)) is not { Bar: null, Free: true } inn || inn.Family != f.Id) continue;
            var seat = r.Places[s.Market.Seat]; long had = f.Coins, purse = guest.Coins, box = seat.Treasury; float ale = f.Stock[(int)Ware.Ale]; double due = guest.CheerDue; long levy = (long)(inn.Price * seat.Dues);
            Assert.True(r.TakeCheer(guest, r.HomeOf(f), inn.Price)); Assert.Equal(purse - inn.Price, guest.Coins); Assert.Equal(had + inn.Price - levy, f.Coins); Assert.Equal(box + levy, seat.Treasury); Assert.Equal(ale - Realm.AleInCheer, f.Stock[(int)Ware.Ale], 3);
            Assert.Equal(Math.Max(0, due - 1), guest.CheerDue, 6); Assert.Equal(r.CoinsBrought, r.CountCoins()); return;
        }
        throw new Xunit.Sdk.XunitException("no innkeeper in the land has ale to serve");
    }

    /// <summary>
    /// What somebody who would serve goes by: what is paid for, and what is asked for beyond what is on offer. Beds asked for and left, with
    /// more beds on offer than are taken, are no custom for one more innkeeper.
    /// </summary>
    [Fact]
    public void TheCustomForAServiceIsWhatIsBoughtAndWhatIsAskedForBeyondWhatIsOnOffer()
    {
        var m = new Market(); int w = (int)Ware.Lodging;
        // Nobody serves yet: what people ask for is all there is to go by.
        m.Want[w] = 6; m.Made[w] = 0; m.Sold[w] = 0; Assert.Equal(6, Realm.Custom(m, Ware.Lodging), 6);
        // Too little on offer, all of it taken: the rest of what is asked for is custom still.
        m.Made[w] = 2; m.Sold[w] = 2; Assert.Equal(6, Realm.Custom(m, Ware.Lodging), 6);
        // More on offer than is asked for, and little taken: what is taken is the custom.
        m.Made[w] = 10; m.Sold[w] = 1.4; Assert.Equal(1.4, Realm.Custom(m, Ware.Lodging), 6);
        // Some on offer, some of that left: what was left counts for nothing, what nobody offered still counts.
        m.Made[w] = 4; m.Sold[w] = 1; Assert.Equal(3, Realm.Custom(m, Ware.Lodging), 6);
        // Never more than is asked for.
        m.Made[w] = 3; m.Sold[w] = 5; Assert.Equal(6, Realm.Custom(m, Ware.Lodging), 6);
    }
}
