using LivingWorld.Sim;

namespace LivingWorld.Tests;

public class PremisesAndCrafts
{
    static World Morning(int days = 0, int trolls = 0, ulong seed = 1)
    {
        var w = new World(new WorldOptions { Seed = seed, People = 3000, Trolls = trolls });
        w.RunDays(days);
        while (w.Hour != 9) w.StepHour();
        return w;
    }
    static Settler Rich(World w) => w.Settle(20_000);

    [Fact]
    public void People_work_in_rooms_they_own_or_pay_for_and_no_room_is_overfull()
    {
        var w = Morning(5);
        int renting = 0, own = 0;
        foreach (var p in w.People.Where(p => p.Alive && p.RoomDay == w.Day && p.Room >= 0))
        {
            var r = w.Premises[p.Room];
            Assert.Equal(Workrooms.For(p.Job), r.Fitting);
            if (r.Owner == p.Household) own++; else renting++;
        }
        Assert.True(own > 10 && renting > 10, $"{own} own, {renting} rent");
        Assert.All(w.Premises, r => Assert.InRange(r.Used, 0, r.Places));
    }

    [Fact]
    public void Rooms_are_opened_and_given_up_and_the_fees_part_ways_while_the_books_stay_straight()
    {
        var w = new World(new WorldOptions { Seed = 2, People = 3000, Trolls = 200 });
        w.RunDays(1);
        int first = w.Premises.Count;
        for (int d = 0; d < 120; d++) { w.RunDays(1); Assert.Equal(w.CoinsAtStart, w.CountCoins()); Assert.All(w.Households, h => Assert.True(h.Coins >= 0)); }
        Assert.True(w.Premises.Count > first + 5, "nobody opened a room");
        Assert.Contains(w.Premises, r => !r.Stands);
        Assert.True(w.Premises.Where(r => r.Stands).Select(r => r.Fee).Distinct().Count() > 5);
    }

    [Fact]
    public void Same_seed_same_rooms()
    {
        World a = Morning(30, 120), b = Morning(30, 120);
        Assert.Equal(a.Premises.Select(r => (r.Owner, r.Fee, r.Places, r.Stands)), b.Premises.Select(r => (r.Owner, r.Fee, r.Places, r.Stands)));
        Assert.Equal(a.Fingerprint(), b.Fingerprint());
    }

    [Fact]
    public void A_burnt_house_takes_its_room_with_it_until_it_is_rebuilt()
    {
        var w = Morning();
        var r = w.Premises.First(r => r.House >= 0);
        Assert.True(w.Usable(r));
        w.Houses[r.House].Stage = 1;
        Assert.False(w.Usable(r));
        Assert.False(w.RentRoom(Rich(w), r));
        w.Houses[r.House].Stage = House.Finished;
        Assert.True(w.Usable(r));
    }

    [Fact]
    public void A_place_is_paid_for_by_the_day_and_the_owner_has_the_coins()
    {
        var w = Morning(8);
        var s = Rich(w);
        var r = w.Premises.First(r => w.Usable(r) && r.Used < r.Places && r.Owner >= 0);
        long owner = w.Households[r.Owner].Coins, mine = s.Coins; int fee = r.Fee;
        Assert.False(w.MayUse(s, r));
        Assert.True(w.RentRoom(s, r));
        Assert.True(w.MayUse(s, r));
        Assert.False(w.RentRoom(s, r));
        Assert.Equal((mine - fee, owner + fee - fee / 16), (s.Coins, w.Households[r.Owner].Coins));
        for (int h = 0; h < 24; h++) w.StepHour();
        Assert.False(w.MayUse(s, r));
        Assert.False(w.RentRoom(w.Settle(), r));                // not a coin to their name
        Assert.Equal(w.CoinsAtStart, w.CountCoins());
    }

    [Fact]
    public void A_smithy_is_needed_for_a_tool_and_an_oven_saves_grain()
    {
        var w = Morning();
        var s = Rich(w); var field = new Point(300, -2000);
        s.Take(Stuff.Ore, 3); s.Take(Stuff.Grain, 30);
        Assert.Equal(0, w.Make(s, Craft.Forge, field, 1).Made);
        Assert.Equal(10, w.Make(s, Craft.Bake, field, 10).Made);
        Assert.Equal((15, 10), (s.Has(Stuff.Grain), s.Has(Stuff.Bread)));
        Assert.NotNull(w.OpenRoom(s, Fitting.Forge, field)); Assert.NotNull(w.OpenRoom(s, Fitting.Oven, new Point(305, -2000)));
        Assert.Null(w.OpenRoom(s, Fitting.Oven, field));        // two rooms on one spot
        Assert.Equal(3, w.Make(s, Craft.Forge, field, 9).Made);
        Assert.Equal(15, w.Make(s, Craft.Bake, field, 99).Made);
        Assert.Equal((0, 0, 25, 3), (s.Has(Stuff.Grain), s.Has(Stuff.Ore), s.Has(Stuff.Bread), s.Has(Stuff.Tool)));
        Assert.Equal(0, w.Make(s, Craft.Bake, field, 5).Made);
        Assert.Equal(0, w.Make(new Settler(), Craft.Bake, field, 5).Made);
    }

    [Fact]
    public void Townsfolk_come_and_pay_for_a_place_in_a_settlers_bakehouse_if_the_price_is_right()
    {
        var w = Morning();
        var s = w.Settle();
        var room = w.OpenRoom(s, Fitting.Oven, new Point(40, 40), 6)!;
        long before = 0;
        for (int d = 0; d < 20; d++) { w.SetFee(s, room, Workrooms.LowestFee); w.RunDays(1); }
        Assert.True(s.Coins > before, "nobody came");
        long cheap = s.Coins;
        for (int d = 0; d < 20; d++) { w.SetFee(s, room, Workrooms.HighestFee); w.RunDays(1); }
        Assert.Equal(cheap, s.Coins);
        Assert.False(w.SetFee(w.Settle(), room, 1));
        Assert.True(w.CloseRoom(s, room));
        Assert.False(w.Usable(room));
        Assert.Equal(w.CoinsAtStart, w.CountCoins());
    }

    [Fact]
    public void Grain_bread_and_tools_can_be_bought_and_sold_at_the_stalls()
    {
        var w = Morning(3);
        var s = Rich(w);
        foreach (var g in new[] { Good.Grain, Good.Bread, Good.Tool })
        {
            var what = World.StuffOf(g)!.Value;
            var (offer, n) = Enumerable.Range(0, 200).Select(i => w.OfferAt(g, i)).Where(o => o is { Stock: > 0 }).Select(o => (o!.Value, 1)).First();
            Assert.Equal(1, w.BuyFrom(s, offer.Seller, what, n).Units);
            Assert.Equal(1, s.Has(what));
            Assert.Equal(1, w.SellTo(s, offer.Seller, what, 1).Units);
            Assert.Equal(0, s.Has(what));
        }
        Assert.Equal(0, w.BuyFrom(s, w.OfferAt(Good.Wood, 0)!.Value.Seller, Stuff.Plank, 1).Units);     // timber is sold as logs
        Assert.Equal(w.CoinsAtStart, w.CountCoins());
    }
}
