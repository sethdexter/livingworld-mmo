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
    /// Seed 1, where travellers come often enough to see them within weeks.
    /// </summary>
    static (Realm R, Settler Who, Settlement Place, Point[] Patch, Hostel H) Inn(int season = 0)
    {
        var r = new Realm(new RealmOptions { Seed = 1 }); r.RunDays(8 * World.DaysPerYear + season * 30 + 1); var who = r.Settle(5000);
        var place = r.Places.Where(p => p.Living && p.Market.Seat == p.Id).OrderByDescending(p => p.People).First(); var patch = Nine(r, who, place); r.SetBuilt(who, patch, None);
        who.Take(Ware.Plank, 4 * Realm.PlanksForABed); who.Take(Ware.Cloth, 4); if (who.Has(Ware.Tool) < 1) who.Take(Ware.Tool, 1);
        foreach (int k in new[] { 0, 2, 6, 8 }) { Assert.NotNull(r.MakeBed(who, patch[k])); if (k != 8) Assert.True(r.LetBed(who, patch[k], true)); }
        var h = r.HostelAt(who, patch[0]); Assert.NotNull(h); Assert.Equal(3, r.BedsLet(h!)); return (r, who, place, patch, h!);
    }
    static void Days(Realm r, Settler who, Point at, int days, Func<bool>? until = null, int logs = 0) { for (int d = 0; d < days && until?.Invoke() != true; d++) { if (who.Has(Ware.Bread) < 3) who.Take(Ware.Bread, 10); if (who.Has(Ware.Log) < logs) who.Take(Ware.Log, logs - who.Has(Ware.Log)); r.Drink(who, at); r.StepDay(); } }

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
        Assert.Equal(0, r.BedsFit(h)); Days(r, who, patch[4], 12); Assert.Equal(0, h.Guests);
        // A chest of logs in the middle: one fire does for all three, and it burns on nights somebody came.
        who.Take(Ware.Plank, Realm.PlanksForAChest); r.Drink(who, patch[4]); var chest = r.MakeChest(who, patch[4]); Assert.NotNull(chest); who.Take(Ware.Log, 5); Assert.Equal(5, r.PutIn(who, patch[4], Ware.Log, 5));
        Assert.Equal(3, r.BedsFit(h)); int need = r.LogsANight(r.BedOf(who, patch[0])!); Assert.Equal(Realm.FireLogs, need);
        // The keeper at home with logs of their own: their fire does for the guests' beds round it, and the chest is not touched.
        Days(r, who, patch[4], 30, () => h.Guests > 0, logs: need); Assert.True(h.Guests > 0, "no guest in 30 winter days"); Assert.Equal(Night.Home, who.Slept); Assert.Equal(5, chest!.Has(Ware.Log)); Assert.DoesNotContain("on the fire", h.Word);
        // The keeper away and a host in the house: the guests' fire burns the logs laid by, on nights somebody came and on no others.
        Assert.True(r.HireHost(who, patch[0])); r.MoveTakings(who, patch[0], h.Wage * 40L); var away = new Point(patch[4].X + 800, patch[4].Y); int came = h.Guests; Days(r, who, away, 1, logs: need);
        Days(r, who, away, 30, () => h.Guests > came, logs: need); Assert.True(h.Guests > came, "no guest in 30 winter days with a host"); Assert.Equal(5 - need, chest.Has(Ware.Log)); Assert.Contains("on the fire", h.Word);
        // Two logs left do not make a fire: the beds are not fit again until more are laid by.
        Assert.Equal(0, r.BedsFit(h)); Assert.Equal(r.CoinsBrought, r.CountCoins());
        // Saved and read again, the letting is as it was.
        var back = Keeping.Read(Keeping.Write(new Kept { Land = new RealmFrames(r), You = who })); var br = back.Land.Realm; var hb = Assert.Single(br.Hostels); Assert.Same(back.You, hb.Keeper); Assert.Equal(h.Asks, hb.Asks); Assert.Equal(h.Till, hb.Till);
        Assert.Equal(h.Guests, hb.Guests); Assert.Equal(3, br.BedsLet(hb)); Assert.Equal(h.Word, hb.Word); Assert.Equal(r.CountCoins(), br.CountCoins());
    }
}
