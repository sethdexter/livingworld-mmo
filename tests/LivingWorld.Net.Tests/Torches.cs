using LivingWorld.Net;
using LivingWorld.Sim;
using Xunit;

public class Torches
{
    [Fact] public void ATorchTakesALogAndOthersSeeIt()
    {
        using var host = new Host(new HostOptions { Port = 0, Years = 1, SecondsPerHour = 600, Opens = 21 }); using var a = new Visit("127.0.0.1", host.Port);
        Assert.True(SharedLand.Until(host, new[] { a }, () => a.Now != null && a.Stands.Purse != "", 40), a.Gone); using var b = new Visit("127.0.0.1", host.Port); Assert.True(SharedLand.Until(host, new[] { a, b }, () => b.Now != null && b.Stands.Purse != "", 40), b.Gone);
        var me = host.Realm.Settlers[0]; string told = ""; a.Told += t => told = t; me.Spend(Ware.Log, me.Has(Ware.Log));
        a.Do("torch"); Assert.True(SharedLand.Until(host, new[] { a, b }, () => told != "")); Assert.Contains("you have none", told); Assert.False(a.Stands.Torch);
        me.Take(Ware.Log, 2); a.Do("torch"); Assert.True(SharedLand.Until(host, new[] { a, b }, () => a.Stands.Torch && b.About.Values.Any(s => s.Lit && Map.Distance(new Point(s.X, s.Y), a.At) < 1)), told); Assert.Equal(1, me.Has(Ware.Log));
        // Rain puts it out, and what is left can be lit again.
        Assert.Contains("rain", host.Realm.Burn(me, 0, Arm.None, rained: true)); Assert.False(me.TorchLit); host.Realm.Torch(me, Arm.None); Assert.True(me.TorchLit);
        // It burns down, and then it is out for everybody.
        Assert.Null(host.Realm.Burn(me, Realm.TorchBurns / 2, Arm.None)); Assert.Contains("burnt out", host.Realm.Burn(me, Realm.TorchBurns, Arm.None)); Assert.True(SharedLand.Until(host, new[] { a, b }, () => !a.Stands.Torch));
    }
    [Fact] public void ALanternTakesACandleAndRainLeavesItAlight()
    {
        using var host = new Host(new HostOptions { Port = 0, Years = 1, SecondsPerHour = 600, Opens = 21 }); using var a = new Visit("127.0.0.1", host.Port);
        Assert.True(SharedLand.Until(host, new[] { a }, () => a.Now != null && a.Stands.Purse != "", 40), a.Gone); using var b = new Visit("127.0.0.1", host.Port); Assert.True(SharedLand.Until(host, new[] { a, b }, () => b.Now != null && b.Stands.Purse != "", 40), b.Gone);
        var me = host.Realm.Settlers[0]; me.Take(Ware.Lantern, 1); me.Take(Ware.Candle, 2); int had = me.Has(Ware.Candle); a.Do("torch");
        Assert.True(SharedLand.Until(host, new[] { a, b }, () => a.Stands is { Torch: true, Lantern: true } && b.About.Values.Any(s => s is { Lit: true, Lantern: true } && Map.Distance(new Point(s.X, s.Y), a.At) < 1))); Assert.Equal(had - 1, me.Has(Ware.Candle));
        Assert.Null(host.Realm.Burn(me, 0, Arm.None, rained: true)); Assert.True(me.TorchLit);
        // The next candle goes in by itself, and when there is none it is dark.
        Assert.Contains("fresh candle", host.Realm.Burn(me, Realm.CandleBurns, Arm.None)); me.Spend(Ware.Candle, me.Has(Ware.Candle)); Assert.Contains("burnt down", host.Realm.Burn(me, Realm.CandleBurns, Arm.None)); Assert.False(me.TorchLit);
    }
}
