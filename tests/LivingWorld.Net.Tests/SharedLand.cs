using System.Reflection;
using LiteNetLib;
using LiteNetLib.Utils;
using LivingWorld.Net;
using LivingWorld.Sim;

public class SharedLand
{
    /// <summary>Runs both ends until something is so, or gives up.</summary>
    internal static bool Until(Host host, Visit[] all, Func<bool> so, double seconds = 20)
    {
        var t = System.Diagnostics.Stopwatch.StartNew(); double last = 0;
        while (t.Elapsed.TotalSeconds < seconds) { double now = t.Elapsed.TotalSeconds; host.Step(); foreach (var v in all) v.Step(now - last); last = now; if (so()) return true; Thread.Sleep(5); }
        return so();
    }
    internal static Host Land(double hour = 600, int years = 1, string? file = null) => new(new HostOptions { Port = 0, Years = years, SecondsPerHour = hour, File = file });

    [Fact]
    public void ALandArrivesAsItIsAndKeepsUpHourAfterHour()
    {
        using var host = Land(hour: 0.12, years: 3); using var a = new Visit("127.0.0.1", host.Port); int turned = 0; long seen = -1; a.Turned += f => { if (Protocol.HourOf(f) != seen) { seen = Protocol.HourOf(f); turned++; } };
        Assert.True(Until(host, new[] { a }, () => a.Now != null, 40), a.Gone);
        Assert.True(Until(host, new[] { a }, () => turned >= 60, 60), $"{turned} hours, {a.Gone}");
        // The same hour at both ends, part by part.
        Assert.True(Until(host, new[] { a }, () => Protocol.HourOf(a.Now!) == host.Clock.Hour));
        var now = (Frame)typeof(Host).GetField("_now", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(host)!;
        foreach (var part in new[] { "Homes", "Commons", "Wear", "Trees", "Works", "Beds", "Herds", "Tents", "Places", "HouseLived", "HouseStages", "Counters", "Camps", "Wall" })
        {
            var x = (Array)typeof(Frame).GetField(part)!.GetValue(now)!; var y = (Array)typeof(Frame).GetField(part)!.GetValue(a.Now)!; Assert.Equal(x.Length, y.Length);
            for (int i = 0; i < x.Length; i++) Same(x.GetValue(i), y.GetValue(i), part);
        }
        // Everybody within sight at this moment is there, and is where the server has them.
        double at = host.Clock.Part; int near = 0;
        for (int i = 0; i < now.Count; i++)
        {
            ref readonly var w = ref now.Walkers[i]; w.At(at, out var p, out _, out _); if (Map.Distance(p, a.At) > Protocol.SeesPeople - 60) continue; near++;
            int id = w.Id; var there = a.Now!.Walkers.Take(a.Now.Count).Single(o => o.Id == id); there.At(at, out var q, out _, out _); Assert.True(Map.Distance(p, q) < 0.1, $"{Map.Distance(p, q)} m off");
        }
        Assert.True(near > 5, $"only {near} near");
        static void Same(object? x, object? y, string where)
        {
            if (x is double d) { Assert.True(Math.Abs(d - (double)y!) <= 1e-3 + Math.Abs(d) * 1e-6, where); return; }
            if (x is Array a) { var b = (Array)y!; Assert.Equal(a.Length, b.Length); if (a is byte[] m) { Assert.True(m.AsSpan().SequenceEqual((byte[])y!), where); return; } for (int i = 0; i < a.Length; i++) Same(a.GetValue(i), b.GetValue(i), where); return; }
            if (x == null || x.GetType().IsPrimitive || x is string || x.GetType().IsEnum) { Assert.Equal(x, y); return; }
            foreach (var f in x.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)) Same(f.GetValue(x), f.GetValue(y), where + "." + f.Name);
        }
    }

    [Fact]
    public void TwoPlayersSeeEachOtherWalkAndHearEachOther()
    {
        using var host = Land(); using var a = new Visit("127.0.0.1", host.Port); using var b = new Visit("127.0.0.1", host.Port); var both = new[] { a, b };
        Assert.True(Until(host, both, () => a.Now != null && b.Now != null && a.Others.Length == 1 && b.Others.Length == 1, 40));
        // They may have arrived out of earshot of each other, so one walks up to the other.
        var from = a.At; var to = b.At; double all = Map.Distance(from, to); string? heard = null; b.Said += (who, text) => heard = $"{who}:{text}"; var t = System.Diagnostics.Stopwatch.StartNew();
        Assert.True(Until(host, both, () => { a.Stand(Map.Between(from, to, Math.Min(1, t.Elapsed.TotalSeconds * 5 / Math.Max(all, 0.1))), 0, 1, Gait.Run); return Map.Distance(new(b.Others[0].X, b.Others[0].Y), to) < 0.01; }));
        Assert.Equal(a.Me, b.Others[0].Id); a.Say("Well met."); Assert.True(Until(host, both, () => heard != null)); Assert.Equal($"{a.Me}:Well met.", heard);
        a.Dispose(); Assert.True(Until(host, new[] { b }, () => b.Others.Length == 0));
    }

    [Fact]
    public void NobodyLeapsAcrossTheLand()
    {
        using var host = Land(); using var a = new Visit("127.0.0.1", host.Port); using var b = new Visit("127.0.0.1", host.Port); var both = new[] { a, b };
        Assert.True(Until(host, both, () => a.Now != null && b.Others.Length == 1, 40)); var home = a.At; Point? put = null; a.Put += p => put = p;
        a.Stand(new(home.X + 200, home.Y), 0, 0, Gait.Run); Assert.True(Until(host, both, () => put != null)); Assert.True(Map.Distance(put!.Value, home) < 0.01);
        Assert.True(Map.Distance(new(b.Others[0].X, b.Others[0].Y), home) < 0.01);
        // And after being put back they can walk on.
        Assert.True(Until(host, both, () => { a.Stand(new(home.X + 1, home.Y), 0, 0, Gait.Walk); return Math.Abs(b.Others[0].X - home.X - 1) < 0.01; }));
    }

    [Fact]
    public void ARiderIsSeenToRideAndMayGoAsFastAsTheHorse()
    {
        using var host = Land(); using var a = new Visit("127.0.0.1", host.Port); using var b = new Visit("127.0.0.1", host.Port); var both = new[] { a, b };
        Assert.True(Until(host, both, () => a.Now != null && b.Others.Length == 1 && a.Stands.Purse != "", 40)); var me = host.Realm.Settlers[a.Me - 1]; void Is(string what, object to) => typeof(Settler).GetProperty(what)!.SetValue(me, to); Is("HasHorse", true); Is("HorseFed", 1.0);
        // Out from between the houses first: nobody rides at somebody's door.
        var from = a.At; double far = 0; var t = System.Diagnostics.Stopwatch.StartNew(); double last = 0; a.Do("horse");
        Assert.True(Until(host, both, () => { if (!a.Stands.Along.Riding) { a.Do("horse"); far = Math.Min(60, t.Elapsed.TotalSeconds * 5); a.Stand(new(from.X, from.Y + far), 0, 0, Gait.Run); return false; } return b.Others[0].Along.Riding && a.Stands.Swifter > 0.9; }));
        double start = far; t.Restart(); int puts = host.PutBack;
        Assert.True(Until(host, both, () => { double now = t.Elapsed.TotalSeconds; far = Math.Min(start + 60, start + now * 13); if (now > last + 0.05) { last = now; a.Stand(new(from.X, from.Y + far), 0, 0, Gait.Run); } return far >= start + 60 && Math.Abs(b.Others[0].Y - from.Y - far) < 0.1; })); Assert.Equal(puts, host.PutBack);
    }

    [Fact]
    public void OnlyTheSameBuildGetsInAndNonsenseIsShownTheDoor()
    {
        using var host = Land(); var ears = new EventBasedNetListener(); var odd = new NetManager(ears); odd.Start(); string? why = null; bool gone = false; ears.PeerDisconnectedEvent += (_, i) => { gone = true; try { why = i.AdditionalData.GetString(200); } catch { } };
        odd.Connect("127.0.0.1", host.Port, "another game"); Assert.True(Until(host, Array.Empty<Visit>(), () => { odd.PollEvents(); return gone; })); Assert.Contains("different versions", why);
        using var a = new Visit("127.0.0.1", host.Port); Assert.True(Until(host, new[] { a }, () => a.Now != null, 40)); gone = false;
        var w = new NetDataWriter(); w.Put(Protocol.Key); using var key = Sealed.NewKey(); w.PutBytesWithLength(Sealed.Shown(key)); bool greeted = false; ears.NetworkReceiveEvent += (_, _, _, _) => greeted = true; var peer = odd.Connect("127.0.0.1", host.Port, w); Assert.True(Until(host, new[] { a }, () => { odd.PollEvents(); return greeted; })); Assert.Equal(1, host.Players);
        peer!.Send(new byte[] { 200, 1, 2, 3 }, DeliveryMethod.ReliableOrdered); Assert.True(Until(host, new[] { a }, () => { odd.PollEvents(); return gone && host.Players == 1; })); Assert.Null(a.Gone); odd.Stop();
    }

    [Fact]
    public void TheLandGoesOnFromWhereTheServerStopped()
    {
        string file = Path.Combine(Path.GetTempPath(), $"shared-{Guid.NewGuid():N}.land"); long left; int people;
        try
        {
            using (var host = Land(hour: 0.05, file: file)) { using var stop = new CancellationTokenSource(400); host.Run(stop.Token); left = host.Clock.Hour; people = host.Realm.People; }
            using var again = Land(hour: 600, file: file); Assert.Equal(left, again.Clock.Hour); Assert.Equal(people, again.Realm.People);
        }
        finally { File.Delete(file); }
    }
}
