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
        Assert.Empty(wilds.Restored(4 + Labour.RockRests - 1));
        Assert.Equal(new[] { 9000 }, wilds.Restored(4 + Labour.RockRests));
        Assert.Equal(0, wilds.LoadsTaken(9000));
        Assert.Equal(new[] { 7 }, wilds.Restored(3 + Labour.TreeGrowsBack));
        Assert.True(wilds.Stands(7));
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
}
