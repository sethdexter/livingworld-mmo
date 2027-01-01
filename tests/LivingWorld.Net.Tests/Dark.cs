using System.Reflection;
using LivingWorld.Net;
using LivingWorld.Sim;
namespace LivingWorld.Net.Tests;

public class Dark
{
    [Fact]
    public void GoblinsComeForAPlayerAndCanBeKilled()
    {
        using var host = new Host(new HostOptions { Port = 0, Years = 1, Dark = true, SecondsPerHour = 600, Opens = 12 }); using var a = new Visit("127.0.0.1", host.Port); var one = new[] { a };
        Assert.True(SharedLand.Until(host, one, () => a.Now != null, 40)); var field = SharedFights.Field(host); SharedFights.Place(host, a, field);
        int first = host.Realm.NewBand(Threat.Goblin);
        lock (typeof(Host).GetField("_gate", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(host)!) typeof(Host).GetMethod("Arrive", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(host, new object?[] { field, 24.0, first, 3, null });
        IEnumerable<Seen> Goblins() => a.About.Values.Where(s => s.Figure == Figure.Goblin);
        Assert.True(SharedLand.Until(host, one, () => Goblins().Count() == 3, 10), "no goblins in sight");
        host.Realm.Settlers[a.Who].GiveArm();
        a.Do("arm"); Assert.True(SharedLand.Until(host, one, () => a.Stands.Arm == Arm.Axe, 5)); var sw = System.Diagnostics.Stopwatch.StartNew(); double struck = -1;
        Assert.True(SharedLand.Until(host, one, () =>
        {
            var near = Goblins().Where(s => s.Does != Does.Fall).OrderBy(s => Map.Distance(new(s.X, s.Y), a.At)).FirstOrDefault();
            if (sw.Elapsed.TotalSeconds - struck > 0.45 && near.Figure == Figure.Goblin && Map.Distance(new(near.X, near.Y), a.At) < 2.1) { struck = sw.Elapsed.TotalSeconds; a.Strike((float)Math.Atan2(near.Y - a.At.Y, near.X - a.At.X)); }
            return Goblins().Any(s => s.Does == Does.Fall);
        }, 60), $"none fell, health {a.Body.Health}");
    }
}
