using LivingWorld.Net;
using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Net.Tests;

/// <summary>A fire burns the logs put on it and nothing else.</summary>
public class Fires
{
    [Fact]
    public void AFireIsLitFedAndSatByAndBurnsOnlyItsLogs()
    {
        using var host = SharedLand.Land(); using var a = new Visit("127.0.0.1", host.Port);
        Assert.True(SharedLand.Until(host, new[] { a }, () => a.Now != null && a.Stands.Purse.StartsWith("500 coins"), 40), a.Gone);
        var me = host.Realm.Settlers[0]; me.Take(Ware.Log, 3);
        a.Do("mine"); Assert.True(SharedLand.Until(host, new[] { a }, () => a.Page?.Lines.Any(l => l.Knobs.Any(k => k.Id == "firelight" && k.Can)) == true, 10), "no fire offered: " + a.Page?.Title);
        a.Do("firelight"); Assert.True(SharedLand.Until(host, new[] { a }, () => host.Realm.Campfires.Count == 1 && a.Things.Any(t => t.Own == Own.Fire) && a.Page?.Title == "A fire", 10), $"fires {host.Realm.Campfires.Count}, page {a.Page?.Title}");
        a.Do("firefeed"); Assert.True(SharedLand.Until(host, new[] { a }, () => me.Has(Ware.Log) == 1, 10));
        var fire = host.Realm.Campfires[0]; double hour = host.Clock.Hour % 24 + host.Clock.Part;
        Assert.InRange(host.Realm.HoursLeft(fire, hour), 2 * Realm.HoursALog - 1, 2 * Realm.HoursALog); Assert.False(host.Realm.Burns(fire, hour + 2 * Realm.HoursALog + 0.1));
        a.Do("firesit"); Assert.True(SharedLand.Until(host, new[] { a }, () => a.Stands.Doing == Busy.Sit, 10));
    }
}
