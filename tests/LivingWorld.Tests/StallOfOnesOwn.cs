using LivingWorld.Sim;

namespace LivingWorld.Tests;

/// <summary>A stall that earns while its keeper is away: who is told to take one, and what they are led to do with it.</summary>
public class StallOfOnesOwn
{
    static (Realm Land, Settler Me, Settlement Home, Bench? Oven) Baker(bool bench, int market = 0)
    {
        var land = new Realm(new RealmOptions { Seed = 6 }); land.RunDays(World.DaysPerYear * 8);
        var home = land.Places.Where(p => p.Living && p.Market.Seat == p.Id).OrderByDescending(p => p.People).ElementAt(market); var me = land.Settle(2000); land.SetHeart(me, "stall"); me.Take(Ware.Hammer, 2); me.Take(Ware.Grain, 40);
        Bench? oven = null;
        if (bench)
        {
            for (int i = 0; i < 900 && oven == null; i++) { double q = 6 + i * .3; oven = land.BeginShop(me, new Point(home.Centre.X + q * Math.Cos(i * 2.4), home.Centre.Y + q * Math.Sin(i * 2.4)), Job.Baker); }
            Assert.NotNull(oven); foreach (var (w, n) in Callings.Of(Job.Baker)!.Kit) me.Take(w, (int)Math.Ceiling(n));
            for (int d = 0; d < 12 && !oven!.Gear.Ready; d++) { while (land.WorkShop(me, oven.At).Done) { } land.StepDay(); }
            Assert.True(oven!.Gear.Ready);
        }
        return (land, me, home, oven);
    }

    [Fact]
    public void Nobody_is_sent_to_the_market_with_nothing_of_their_own_to_sell()
    {
        var (land, me, home, _) = Baker(false); me.Take(Ware.Plank, 8);
        Assert.Null(land.StallFor(me)); Assert.DoesNotContain(land.Prospects(me, home.Centre, 9, 12), p => p.Id == "stall.best");
        var (with, baker, seat, _) = Baker(true); Assert.Null(with.StallFor(baker));
    }

    [Fact]
    public void A_baker_with_bread_is_led_to_a_stall_that_takes_coins_while_they_are_away()
    {
        // Not every village buys enough bread to keep a stall: one of the three largest markets does.
        var (land, me, home, _) = Enumerable.Range(0, 3).Select(i => { var b = Baker(true, i); b.Me.Take(Ware.Bread, 40); b.Me.Take(Ware.Plank, 8); return b; }).First(b => b.Land.StallFor(b.Me) != null);
        string Next() => land.Prospects(me, home.Centre, 9, 12).FirstOrDefault(p => p.Id == "stall.best")?.What ?? "";
        Assert.NotNull(land.StallFor(me)); Assert.StartsWith("Take a stall", Next());
        var stall = land.OpenBooth(me, home.Id); Assert.NotNull(stall); Assert.StartsWith("Find somebody", Next());
        land.MoveCoins(stall!, 300); Assert.True(land.HireClerk(stall!)); Assert.StartsWith("Put your", Next());
        land.Shelve(stall!, Ware.Bread, land.ToSpare(me, Ware.Bread)); land.Shelve(stall!, Ware.Grain, land.ToSpare(me, Ware.Grain));
        long before = stall!.Till; int bread = stall.Has(Ware.Bread); for (int d = 0; d < 5; d++) land.StepDay();
        Assert.True(stall.Has(Ware.Bread) < bread, "nobody bought any bread"); Assert.True(stall.Till > before, $"the till went from {before} to {stall.Till}");
    }

    [Fact]
    public void They_keep_a_tool_and_something_to_eat()
    {
        var land = new Realm(new RealmOptions { Seed = 2 }); land.RunDays(30); var me = land.Settle(100); me.Take(Ware.Hammer, 2); me.Take(Ware.Grain, 20); me.Take(Ware.Bread, 10);
        Assert.Equal(1, land.ToSpare(me, Ware.Hammer)); Assert.InRange(land.ToSpare(me, Ware.Grain), 1, 19); Assert.Equal(10, land.ToSpare(me, Ware.Bread));
    }
}
