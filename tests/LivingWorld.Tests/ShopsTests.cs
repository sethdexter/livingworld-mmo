using LivingWorld.Sim;

namespace LivingWorld.Tests;

public class SettlersShops
{
    static (World W, Settler S, Shop Shop) Set(Point at, long till = 3000, ulong seed = 1)
    {
        var w = new World(new WorldOptions { Seed = seed, People = 3000, Trolls = 0 });
        w.RunDays(3);
        var s = w.Settle(20_000);
        var shop = w.OpenShop(s, at)!;
        Assert.Equal(till, w.MoveCoins(s, shop, till));
        return (w, s, shop);
    }
    static void Fill(World w, Settler s, Shop shop, Stuff what, int count) { s.Take(what, count); Assert.Equal(count, w.Shelve(s, shop, what, count)); }

    [Fact]
    public void People_buy_what_is_cheap_and_on_their_way_and_come_back()
    {
        var (w, s, shop) = Set(new Point(50, 0));
        w.TakeUp(s, Profession.Commerce);
        int price = (int)(w.AveragePrice[(int)Good.Bread] * 0.8);
        Assert.True(w.SetAsk(s, shop, Stuff.Bread, price));
        int sold = 0;
        for (int d = 0; d < 12; d++)
        {
            Fill(w, s, shop, Stuff.Bread, 300 - shop.Stock[(int)Stuff.Bread]);
            w.RunDays(1);
            sold += 300 - shop.Stock[(int)Stuff.Bread];
            Assert.Equal(w.CoinsAtStart, w.CountCoins());
        }
        Assert.True(sold > 500 && shop.Regulars > 3, $"{sold} sold, {shop.Regulars} regulars, known to {shop.KnownTo}");
        Assert.True(shop.Till > 3000);
        Assert.True(s.Career.Experience(Profession.Commerce) > 20);
    }

    [Fact]
    public void A_dear_shop_and_one_out_of_the_way_sell_less()
    {
        int Sold(Point at, double share)
        {
            var (w, s, shop) = Set(at);
            w.SetAsk(s, shop, Stuff.Bread, (int)(w.AveragePrice[(int)Good.Bread] * share));
            Fill(w, s, shop, Stuff.Bread, 400); w.RunDays(1);
            return 400 - shop.Stock[(int)Stuff.Bread];
        }
        int good = Sold(new Point(50, 0), 0.8);
        Assert.Equal(0, Sold(new Point(50, 0), 5));
        Assert.True(Sold(new Point(-700, 1100), 0.8) < good / 2, $"{good} by the market");
    }

    [Fact]
    public void A_shop_needs_a_clerk_and_its_rent_and_someone_real_stands_in_it()
    {
        var (w, s, shop) = Set(new Point(50, 0), 0);
        w.RunDays(1);
        Assert.False(shop.Open);
        w.MoveCoins(s, shop, 1000);
        while (w.Hour != 11) w.StepHour();
        Assert.True(shop.Open);
        Assert.Equal(1000 - Shopkeeping.Wage - Shopkeeping.RentAt(shop.At), shop.Till);
        w.MoveCoins(s, shop, 5000);
        int there = 0;
        for (int day = 0; day < 6; day++) { if (shop.Open && Map.Distance(shop.At, w.PositionOf(w.People[shop.Clerk])) < 0.01) there++; w.RunDays(1); while (w.Hour != 11) w.StepHour(); }
        Assert.True(there >= 3, $"at the stall on {there} mornings of 6");      // now and then something keeps a clerk away
        Assert.True(Shopkeeping.RentAt(new Point(0, 0)) > Shopkeeping.RentAt(new Point(600, 0)));
    }

    [Fact]
    public void Makers_sell_on_what_they_have_too_much_of()
    {
        var (w, s, shop) = Set(new Point(50, 0), 10_000);
        Assert.True(w.SetBid(s, shop, Stuff.Grain, (int)w.AveragePrice[(int)Good.Grain] * 2, 40));
        w.RunDays(4);
        Assert.InRange(shop.Stock[(int)Stuff.Grain], 1, 40);
        Assert.True(shop.Till < 10_000 && shop.Till >= 0);
        Assert.Equal(w.CoinsAtStart, w.CountCoins());
    }

    [Fact]
    public void Only_the_keeper_runs_it_and_nothing_is_lost_in_closing()
    {
        var (w, s, shop) = Set(new Point(50, 0), 500);
        var other = w.Settle(5000); other.Take(Stuff.Bread, 5);
        Assert.Equal((0, 0L, false, false), (w.Shelve(other, shop, Stuff.Bread, 5), w.MoveCoins(other, shop, -100), w.SetAsk(other, shop, Stuff.Bread, 1), w.CloseShop(other, shop)));
        Assert.False(w.SetAsk(s, shop, Stuff.Block, 10));           // nobody in the town buys blocks over a counter
        Assert.Null(w.OpenShop(s, new Point(200, 0)));              // one is all a beginner can see to
        Assert.Null(w.OpenShop(other, shop.At));
        Fill(w, s, shop, Stuff.Bread, 7);
        Assert.False(w.CloseShop(s, shop));
        Assert.Equal(7, w.Unshelve(s, shop, Stuff.Bread, 99));
        long before = s.Coins;
        Assert.True(w.CloseShop(s, shop));
        Assert.Equal((before + 500, 0L), (s.Coins, shop.Till));
        Assert.Equal(0, w.Shelve(s, shop, Stuff.Bread, 1));
        s.Take(Stuff.Log, 40);
        Assert.NotNull(w.OpenShop(s, shop.At));
    }

    [Fact]
    public void A_cheap_shop_brings_the_stallholders_down()
    {
        double Price(bool undercut)
        {
            var (w, s, shop) = Set(new Point(50, 0), 5000, 3);
            for (int d = 0; d < 15; d++)
            {
                if (undercut) { w.SetAsk(s, shop, Stuff.Bread, 60); s.Take(Stuff.Bread, 390); w.Shelve(s, shop, Stuff.Bread, 390); s.Take(Stuff.Bread, 390); w.Shelve(s, shop, Stuff.Bread, 390); s.Take(Stuff.Bread, 390); w.Shelve(s, shop, Stuff.Bread, 390); s.Spend(Stuff.Bread, s.Has(Stuff.Bread)); }
                w.RunDays(1);
            }
            return w.People.Where(p => p.Alive && p.Job == Job.Baker && p.Price > 0).Average(p => p.Price);
        }
        double with = Price(true), without = Price(false);
        Assert.True(with < without * 0.97, $"{with:F0} with, {without:F0} without");
    }
}
