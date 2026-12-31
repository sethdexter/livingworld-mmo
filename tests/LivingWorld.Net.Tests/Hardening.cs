using System.Reflection;
using System.Security.Cryptography;
using LiteNetLib;
using LiteNetLib.Utils;
using LivingWorld.Net;
using LivingWorld.Sim;
using static SharedLand;
using static SharedFights;

public class Hardening
{
    [Fact]
    public void UnauthenticatedKnocksDoNotLockOutARealPlayer()
    {
        using var host = new Host(new HostOptions { Port = 0, Years = 1, MostPlayers = 2, SecondsPerHour = 600 });
        var clients = new List<NetManager>();
        try
        {
            for (int i = 0; i < 4; i++)
            {
                var ears = new EventBasedNetListener();
                var net = new NetManager(ears) { AutoRecycle = true };
                clients.Add(net);
                Assert.True(net.Start());
                using var key = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
                var w = new NetDataWriter(); w.Put(Protocol.Key); w.PutBytesWithLength(Sealed.Shown(key));
                net.Connect("127.0.0.1", host.Port, w);
            }
            // Let all 4 unauthenticated peers sit in _knocked without calling Admit.
            for (int i = 0; i < 40; i++) { host.Step(); foreach (var c in clients) c.PollEvents(); Thread.Sleep(10); }
            var knocked = (System.Collections.IDictionary)typeof(Host).GetField("_knocked", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(host)!;
            Assert.True(knocked.Count >= 4, $"expected >= 4 pending knocks, got {knocked.Count}");

            using var a = new Visit("127.0.0.1", host.Port);
            Assert.True(Until(host, new[] { a }, () => { foreach (var c in clients) c.PollEvents(); return a.Now != null; }, 40), a.Gone);
            Assert.Null(a.Gone);
        }
        finally { foreach (var c in clients) c.Stop(); }
    }

    [Fact]
    public void HeightIsClampedNearAVillageHouse()
    {
        using var host = new Host(new HostOptions { Port = 0, Years = 2, SecondsPerHour = 600 });
        using var a = new Visit("127.0.0.1", host.Port);
        var one = new[] { a };
        Assert.True(Until(host, one, () => a.Now != null, 40), a.Gone);
        var house = host.Realm.Houses.First(h => h is { Household: >= 0, Stage: House.Finished });
        var spot = new Point(house.Pitch.Door.X + Math.Cos(house.Pitch.Place.Facing) * 2.5, house.Pitch.Door.Y + Math.Sin(house.Pitch.Place.Facing) * 2.5);
        Place(host, a, spot);
        var g = Guest(host, a);
        var atField = g.GetType().GetField("At")!;
        var upField = g.GetType().GetField("Up")!;
        var next = new Point(spot.X + 0.4, spot.Y);
        Assert.True(Until(host, one, () => { a.Stand(next, 30f, 0, Gait.Stand); return Map.Distance((Point)atField.GetValue(g)!, next) < 0.05; }, 5));
        Assert.InRange((float)upField.GetValue(g)!, 0.7f, 1.5f);
    }
}
