using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Net.Tests;

public class Bins
{
    [Fact] public void WhatLiesSpilledOpensAndIsTakenFromAndPutIntoOneThingAtATime()
    {
        using var host = new Host(new HostOptions { Port = 0, Years = 1, SecondsPerHour = 600, Opens = 12 }); using var a = new Visit("127.0.0.1", host.Port); var one = new[] { a };
        Assert.True(SharedLand.Until(host, one, () => a.Bag != null, 40), a.Gone); var me = host.Realm.Settlers[a.Me - 1]; foreach (var w in Enum.GetValues<Ware>()) me.Spend(w, me.Has(w)); me.Measured = true; host.Realm.Bury(me, a.At, me.Coins);
        me.Take(Ware.Bread, 5); a.Do($"bag:lay:{(int)Ware.Bread}:5"); Assert.True(SharedLand.Until(host, one, () => a.Bag!.Has(Ware.Bread) == 0));
        a.Do("use"); Assert.True(SharedLand.Until(host, one, () => a.Bag!.Open?.Goods[(int)Ware.Bread] == 5));
        a.Do($"bag:out:{(int)Ware.Bread}:2"); Assert.True(SharedLand.Until(host, one, () => a.Bag!.Has(Ware.Bread) == 2 && a.Bag.Open?.Goods[(int)Ware.Bread] == 3));
        a.Do($"bag:in:{(int)Ware.Bread}:1"); Assert.True(SharedLand.Until(host, one, () => a.Bag!.Open?.Goods[(int)Ware.Bread] == 4 && a.Bag.Has(Ware.Bread) == 1));
    }
}
