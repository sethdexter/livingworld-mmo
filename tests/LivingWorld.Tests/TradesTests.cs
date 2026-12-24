using LivingWorld.Sim;

namespace LivingWorld.Tests;

public class GatherMakeAndSell
{
    static World Morning()
    {
        var world = new World(new WorldOptions { People = 2000, Trolls = 0 });
        for (int i = 0; i < 9; i++) world.StepHour();       // the stalls are set out before dawn
        return world;
    }

    [Fact]
    public void A_pack_holds_only_so_much_and_planks_weigh_less_than_the_log_they_came_from()
    {
        var s = new Settler();
        Assert.Equal(Labour.CarryLimit / Labour.Weight[(int)Stuff.Log], s.Take(Stuff.Log, 1000));
        Assert.Equal(0, s.Take(Stuff.Stone, 1));
        Assert.Equal(0, s.RoomFor(Stuff.Log));
        int logs = s.Has(Stuff.Log), weight = s.Weight;
        Assert.True(s.Saw());
        Assert.Equal((logs - 1, Labour.PlanksPerLog), (s.Has(Stuff.Log), s.Has(Stuff.Plank)));
        Assert.True(s.Weight < weight);
        Assert.False(s.Dress());
        Assert.False(s.Spend(Stuff.Plank, 3));
        Assert.Equal(Labour.PlanksPerLog, s.Has(Stuff.Plank));
    }

    [Fact]
    public void Practice_brings_levels_and_levels_quicken_the_work()
    {
        var s = new Settler();
        Assert.Equal(1, s.Level(Calling.Resources));
        bool rose = false;
        for (int i = 0; i < 5; i++) rose |= s.Learn(Calling.Resources, Labour.FellPractice);
        Assert.True(rose);
        Assert.Equal(2, s.Level(Calling.Resources));
        Assert.Equal(1, s.Level(Calling.Infrastructure));
        Assert.True(Labour.Quicker(2) > Labour.Quicker(1));
        for (int level = 1; level < 12; level++)
        {
            Assert.Equal(level, Labour.LevelOf(Labour.PracticeFor(level)));
            if (level > 1) Assert.Equal(level - 1, Labour.LevelOf(Labour.PracticeFor(level) - 1));
        }
    }

    [Fact]
    public void A_building_piece_uses_up_planks_and_blocks_and_gives_them_back_when_it_comes_down()
    {
        var s = new Settler();
        var wall = Lots.PartOf("wall_stone_door")!;
        Assert.False(s.PutUp(wall));
        s.Take(Stuff.Plank, wall.Planks); s.Take(Stuff.Block, wall.Blocks - 1);
        Assert.False(s.CanPutUp(wall));
        Assert.Equal(wall.Planks, s.Has(Stuff.Plank));       // a refusal uses nothing
        s.Take(Stuff.Block, 1);
        Assert.True(s.PutUp(wall));
        Assert.Equal((0, 0), (s.Has(Stuff.Plank), s.Has(Stuff.Block)));
        s.TakeDown(wall);
        Assert.Equal((wall.Planks, wall.Blocks), (s.Has(Stuff.Plank), s.Has(Stuff.Block)));
    }

    [Fact]
    public void Trees_grow_back_and_rocks_rest_and_the_same_load_always_holds_the_ore()
    {
        var wilds = new Wilds();
        Assert.True(wilds.Stands(7));
        wilds.Fell(7, 3);
        Assert.False(wilds.Stands(7));
        for (int load = 0; load < 3; load++) Assert.True(wilds.TakeLoad(9000, 3, 4));
        Assert.False(wilds.TakeLoad(9000, 3, 4));
        var early = wilds.Restored(4 + Labour.RockRests - 1);
        Assert.Empty(early.Trees); Assert.Empty(early.Rocks);
        var rested = wilds.Restored(4 + Labour.RockRests);
        Assert.Empty(rested.Trees);
        Assert.Equal(new[] { 9000 }, rested.Rocks);
        Assert.Equal(0, wilds.LoadsTaken(9000));
        var grown = wilds.Restored(3 + Labour.TreeGrowsBack);
        Assert.Equal(new[] { 7 }, grown.Trees);
        Assert.Empty(grown.Rocks);
        Assert.True(wilds.Stands(7));

        // A tree and a rock may have the same number: the rock resting does not stand the tree up early.
        wilds.Fell(5, 20);
        Assert.True(wilds.TakeLoad(5, 1, 20));
        var first = wilds.Restored(20 + Labour.RockRests);
        Assert.Equal((0, 1), (first.Trees.Count, first.Rocks.Count));
        Assert.False(wilds.Stands(5));
        Assert.Equal(new[] { 5 }, wilds.Restored(20 + Labour.TreeGrowsBack).Trees);
        int withOre = Enumerable.Range(0, 3000).Count(i => Labour.OreIn(i / 10, i % 10));
        Assert.InRange(withOre, 800, 1200);
        Assert.Equal(Labour.OreIn(41, 2), Labour.OreIn(41, 2));
    }

    [Fact]
    public void A_settler_sells_to_a_stallholder_and_no_coin_is_made_or_lost()
    {
        var world = Morning();
        long all = world.CountCoins();
        var s = world.Settle(500);
        Assert.Equal(all, world.CountCoins());
        Assert.Equal(500, s.Coins);

        var offer = world.OfferAt(Good.Wood, 3);
        Assert.NotNull(offer);
        var stall = world.People[offer!.Value.Seller];
        Assert.Equal(Good.Wood, stall.Sells);
        Assert.True(offer.Value.Room > 0 && offer.Value.Price > 0);
        // The same stall has the same keeper all day.
        Assert.Equal(offer.Value.Seller, world.OfferAt(Good.Wood, 3)!.Value.Seller);

        s.Take(Stuff.Log, 4); s.Take(Stuff.Plank, 5);
        int stock = stall.Stock;
        long purse = world.Households[stall.Household].Coins, treasury = world.Treasury;
        var (units, paid) = world.SellTo(s, stall.Id, Stuff.Log, 3);
        Assert.Equal(3, units);
        long cost = 3L * World.PaysFor(Stuff.Log, stall.Price);
        Assert.Equal(cost - cost / 16, paid);
        Assert.Equal((1, 500 + paid, stock + 3), (s.Has(Stuff.Log), s.Coins, stall.Stock));
        Assert.Equal((purse - cost, treasury + cost / 16), (world.Households[stall.Household].Coins, world.Treasury));
        Assert.Equal(all, world.CountCoins());

        // Planks go by the pair, for a little more than the log they were: five planks are two pairs and one over.
        var (pairs, forPlanks) = world.SellTo(s, stall.Id, Stuff.Plank, 99);
        Assert.Equal((2, 1), (pairs, s.Has(Stuff.Plank)));
        Assert.True(World.PaysFor(Stuff.Plank, stall.Price) > World.PaysFor(Stuff.Log, stall.Price));
        Assert.True(forPlanks > 0);
        Assert.Equal(all, world.CountCoins());

        // Nobody at the market deals in rough stone, and a miner does not buy logs.
        s.Take(Stuff.Stone, 2);
        Assert.Equal((0, 0L), world.SellTo(s, stall.Id, Stuff.Stone, 2));
        var ore = world.OfferAt(Good.Ore, 3);
        Assert.NotNull(ore);
        Assert.Equal((0, 0L), world.SellTo(s, ore!.Value.Seller, Stuff.Log, 1));
        Assert.Equal(all, world.CountCoins());
    }

    [Fact]
    public void A_settler_buys_timber_like_anyone_else_and_cannot_overspend_or_overload()
    {
        var world = Morning();
        long all = world.CountCoins();
        var s = world.Settle(0);
        var offer = world.OfferAt(Good.Wood, 0)!.Value;
        var stall = world.People[offer.Seller];
        Assert.Equal((0, 0L), world.BuyFrom(s, stall.Id, Stuff.Log, 1));     // no coin
        s.Take(Stuff.Log, 6);
        world.SellTo(s, stall.Id, Stuff.Log, 6);
        Assert.True(s.Coins > 0);
        int stock = stall.Stock;
        var (bought, cost) = world.BuyFrom(s, stall.Id, Stuff.Log, 100);
        Assert.True(bought >= 1 && bought <= stock);
        Assert.Equal((long)bought * stall.Price, cost);
        Assert.True(s.Coins >= 0 && s.Coins < stall.Price);                   // spent down to less than the price of one more
        Assert.Equal((bought, stock - bought), (s.Has(Stuff.Log), stall.Stock));
        Assert.Equal(all, world.CountCoins());
        Assert.Equal((0, 0L), world.BuyFrom(s, stall.Id, Stuff.Plank, 1));  // planks are made, not bought
        // A week on, with the simulation running, the sum is still exact.
        world.RunDays(7);
        Assert.Equal(all, world.CountCoins());
    }

    [Fact]
    public void The_yards_are_on_open_ground_clear_of_the_roads_and_the_river()
    {
        Assert.True(Map.WoodYard.Y > Map.RiverNorth + 60 && Math.Abs(Map.WoodYard.X) > Map.YardRadius + 6);
        Assert.True(Map.QuarryYard.X > Map.RiverEast + 60);
        Assert.True(Map.Distance(Map.QuarryYard, Map.Quarry) > Map.QuarryRadius + Map.YardRadius);
        Assert.True(Map.Distance(Map.Quarry, Map.Mine) > Map.QuarryRadius + 100);
    }

    [Fact]
    public void Only_a_settler_of_this_world_can_trade_in_it()
    {
        var world = Morning();
        long all = world.CountCoins();
        var seller = world.OfferAt(Good.Wood, 3)!.Value.Seller;
        var stranger = new Settler();
        stranger.Take(Stuff.Log, 5);
        Assert.Equal((0, 0L), world.SellTo(stranger, seller, Stuff.Log, 5));
        Assert.Equal((0, 0L), world.BuyFrom(stranger, seller, Stuff.Log, 1));
        Assert.Equal((5, 0L), (stranger.Has(Stuff.Log), stranger.Coins));
        Assert.Equal(all, world.CountCoins());
        Assert.Empty(world.Settlers);
    }

    [Fact]
    public void A_stall_offers_someone_who_can_really_pay()
    {
        var world = Morning();
        var s = world.Settle();
        s.Take(Stuff.Log, 1);
        // Leave the best stallholder with just enough to pay for one log, which is less than their own asking price.
        var before = world.OfferAt(Good.Wood, 3)!.Value;
        var keeper = world.People[before.Seller];
        var purse = world.Households[keeper.Household];
        long pays = World.PaysFor(Stuff.Log, keeper.Price);
        Assert.True(pays < keeper.Price && purse.Coins >= pays);
        world.Treasury += purse.Coins - pays; purse.Coins = pays;
        var offer = world.OfferAt(Good.Wood, 3)!.Value;
        Assert.Equal(before.Seller, offer.Seller);
        Assert.Equal((1, pays - pays / 16), world.SellTo(s, offer.Seller, Stuff.Log, 1));
        Assert.Equal(world.CoinsAtStart, world.CountCoins());

        // Now they have nothing left to buy with, so the stall offers the next one who has, if anyone near has.
        var next = world.OfferAt(Good.Wood, 3)!.Value;
        Assert.NotEqual(before.Seller, next.Seller);
        Assert.True(next.Room > 0 && next.Purse >= World.PaysFor(Stuff.Log, next.Price));

        // Every stall of the market finds somebody, whatever the number of stallholders.
        for (int stall = 0; stall < 24; stall++)
        {
            Assert.NotNull(world.OfferAt(Good.Wood, stall));
            Assert.NotNull(world.OfferAt(Good.Ore, stall));
        }
    }

    [Fact]
    public void Practice_never_runs_over()
    {
        var s = new Settler();
        s.Learn(Calling.Resources, int.MaxValue);
        int level = s.Level(Calling.Resources);
        Assert.False(s.Learn(Calling.Resources, int.MaxValue));
        Assert.Equal((level, Labour.MostPractice), (s.Level(Calling.Resources), s.Practice[(int)Calling.Resources]));
        Assert.True(Labour.PracticeFor(level + 1) > Labour.MostPractice);
        Assert.True(Labour.PracticeFor(int.MaxValue) > 0);
        Assert.Equal(0, s.Take(Stuff.Log, -5));
        Assert.Equal(Labour.CarryLimit / Labour.Weight[(int)Stuff.Plank], s.Take(Stuff.Plank, int.MaxValue));
        Assert.True(s.Weight <= Labour.CarryLimit);
    }
}
