using LivingWorld.Net;
using LivingWorld.Sim;
using Xunit;

public class Bagged
{
    [Fact] public void GoodsTakeSquaresAndNeverLieOverOneAnother()
    {
        var has = new Dictionary<Ware, int> { [Ware.Pot] = 3, [Ware.Cloth] = 3, [Ware.Bread] = 5, [Ware.Tool] = 1, [Ware.Log] = 9 };
        var laid = Bags.Lay(w => has.GetValueOrDefault(w), false, out int over); Assert.Equal(0, over); Assert.DoesNotContain(laid, p => p.What == Ware.Log);
        foreach (var w in has.Keys.Where(w => w != Ware.Log)) Assert.Equal(has[w], laid.Where(p => p.What == w).Sum(p => p.Count));
        var squares = laid.SelectMany(p => from x in Enumerable.Range(p.X, p.W) from y in Enumerable.Range(p.Y, p.H) select (p.Bag, x, y)).ToList(); Assert.Equal(squares.Count, squares.Distinct().Count());
        Assert.All(squares, q => Assert.True(q.x < Bags.Size[(int)q.Bag].W && q.y < Bags.Size[(int)q.Bag].H && q.Bag != Bag.Pack));
        Bags.Lay(w => w == Ware.Pot ? 7 : 0, false, out over); Assert.Equal(1, over); Bags.Lay(w => w == Ware.Pot ? 7 : 0, true, out over); Assert.Equal(0, over);
    }

    [Fact] public void ThingsStayWhereTheirOwnerPutsThemWhileAllGoesIn()
    {
        var has = new Dictionary<Ware, int> { [Ware.Bread] = 5, [Ware.Pot] = 2 }; int Has(Ware w) => has.GetValueOrDefault(w); var laid = Bags.Lay(Has, false, out _); var loaf = laid.First(p => p.What == Ware.Bread && p.Count == 1);
        var to = loaf with { Bag = Bag.Satchel, X = 4, Y = 3 }; var all = Bags.Lay(Has, false, out int over, new[] { to }.Concat(laid.Where(p => p != loaf)).ToList()); Assert.Equal(0, over); Assert.Contains(to, all); Assert.Equal(5, all.Where(p => p.What == Ware.Bread).Sum(p => p.Count)); Assert.Equal(laid.Count, all.Count);
        // What lay there makes way; and a wish that would leave something out is let go.
        var pot = all.First(p => p.What == Ware.Pot); all = Bags.Lay(Has, false, out over, new[] { loaf with { Bag = pot.Bag, X = pot.X, Y = pot.Y } }.Concat(all.Where(p => p != to)).ToList()); Assert.Equal(0, over); Assert.Equal(2, all.Count(p => p.What == Ware.Pot));
        has = new() { [Ware.Pot] = 5 }; Bags.Lay(Has, false, out int plain); Bags.Lay(Has, false, out over, new[] { new Packed(Bag.Satchel, 1, 1, 2, 2, Ware.Pot, 1) }); Assert.Equal(plain, over);
    }

    [Fact] public void ABodyCarriesFortyKilosAndTwoWeaponsAndTheRestLiesAtTheirFeet()
    {
        using var host = new Host(new HostOptions { Port = 0, Years = 1, SecondsPerHour = 600, Opens = 12 }); using var a = new Visit("127.0.0.1", host.Port); using var b = new Visit("127.0.0.1", host.Port); var both = new[] { a, b };
        Assert.True(SharedLand.Until(host, both, () => a.Bag != null && b.Bag != null, 40), a.Gone); var me = host.Realm.Settlers[a.Me - 1]; foreach (var w in Enum.GetValues<Ware>()) me.Spend(w, me.Has(w)); me.Measured = true; host.Realm.Bury(me, a.At, me.Coins);
        Assert.Equal(4, me.Take(Ware.Log, 9)); Assert.Equal(40, me.Weight); Assert.Equal(0, me.RoomFor(Ware.Bread)); Assert.True(me.Spend(Ware.Log, 4)); Assert.Equal(6, me.Take(Ware.Pot, 9)); Assert.True(me.Spend(Ware.Pot, 6));     // six pots fill the squares, not the back
        me.Take(Ware.Log, 3); a.Do($"bag:lay:{(int)Ware.Log}:2"); a.Do($"bag:layarm:{(int)Arm.Axe}"); Assert.True(SharedLand.Until(host, both, () => a.Bag!.Has(Ware.Log) == 1 && a.Bag.Arms.Length == 0)); Assert.False(me.Owns(Arm.Axe));
        a.Do("use"); a.Do("use"); Assert.True(SharedLand.Until(host, both, () => a.Bag!.Has(Ware.Log) == 3 && a.Bag.Arms.Length == 1)); Assert.Empty(host.Realm.Spills);
        // Others see what is on the back, and that the bag is full.
        a.Do($"bag:hold:{(int)Arm.None}"); Assert.True(SharedLand.Until(host, both, () => b.About.Values.Any(s => s.Slung is { Back: Arm.Axe, Bag: 2 } && Map.Distance(new Point(s.X, s.Y), a.At) < 1)));
        me.Spend(Ware.Log, 3); me.Take(Ware.Leather, 2); a.Do("bag:sew"); Assert.True(SharedLand.Until(host, both, () => a.Bag!.HasPack && b.About.Values.Any(s => s.Slung.Bag == 3))); Assert.Equal(0, me.Has(Ware.Leather));
        host.Realm.Fall(me, a.At, Falls.Everything, true); Assert.False(me.HasPack); Assert.True(host.Realm.Spills[^1].Pack);
    }

    [Fact] public void ACartSetDownStandsThereWithItsLoadForEverybodyToSeeAndIsTakenAlongAgain()
    {
        using var host = new Host(new HostOptions { Port = 0, Years = 1, SecondsPerHour = 600, Opens = 12 }); using var a = new Visit("127.0.0.1", host.Port); using var b = new Visit("127.0.0.1", host.Port); var both = new[] { a, b };
        Assert.True(SharedLand.Until(host, both, () => a.Bag != null && b.Bag != null, 40), a.Gone); var me = host.Realm.Settlers[a.Me - 1]; foreach (var w in Enum.GetValues<Ware>()) me.Spend(w, me.Has(w)); me.Measured = true; host.Realm.Bury(me, a.At, me.Coins);
        Assert.True(host.Realm.CartBuilt(me)); Assert.Equal(12, me.Take(Ware.Log, 12)); Assert.Equal(3, me.Take(Ware.Bread, 3)); Assert.True(SharedLand.Until(host, both, () => a.Bag!.Hauls && a.Bag.OnCart[(int)Ware.Log] == 12)); Assert.Equal(3, a.Bag!.Has(Ware.Bread));
        a.Do("bag:cart:unhitch"); Assert.True(SharedLand.Until(host, both, () => a.Bag!.Cart == CartIs.Here && b.Things.Any(t => t.Own == Own.Cart && t.Logs > 0 && Map.Distance(new(t.X, t.Y), a.At) < 6))); Assert.Equal(0, me.Has(Ware.Log)); Assert.Equal(12, host.Realm.CartOf(me)!.Has(Ware.Log)); Assert.True(me.Weight <= me.Limit);
        a.Do($"bag:unload:{(int)Ware.Log}:1"); a.Do($"bag:load:{(int)Ware.Bread}:3"); Assert.True(SharedLand.Until(host, both, () => a.Bag!.Has(Ware.Log) == 1 && a.Bag.OnCart[(int)Ware.Bread] == 3));
        a.Do("bag:cart:shafts"); Assert.True(SharedLand.Until(host, both, () => a.Bag!.Hauls && b.Things.All(t => t.Own != Own.Cart || t.Logs == 0 || Map.Distance(new(t.X, t.Y), a.At) >= 6))); Assert.Equal((12, 3), (me.Has(Ware.Log), me.Has(Ware.Bread)));
        // Along with them it keeps what was put on it, and can be loaded, unloaded and laid down from.
        Assert.Equal(3, a.Bag!.OnCart[(int)Ware.Bread]); a.Do($"bag:unload:{(int)Ware.Bread}:2"); Assert.True(SharedLand.Until(host, both, () => a.Bag!.Has(Ware.Bread) == 2 && a.Bag.OnCart[(int)Ware.Bread] == 1)); a.Do($"bag:load:{(int)Ware.Bread}:1"); Assert.True(SharedLand.Until(host, both, () => a.Bag!.OnCart[(int)Ware.Bread] == 2));
        a.Do($"bag:lay:{(int)Ware.Bread}:2:1"); Assert.True(SharedLand.Until(host, both, () => a.Bag!.OnCart[(int)Ware.Bread] == 0)); Assert.Equal(1, a.Bag!.Has(Ware.Bread)); Assert.Equal(1, me.Has(Ware.Bread));
    }
}
