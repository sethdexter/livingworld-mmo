using System.Reflection;
using LivingWorld.Net;
using LivingWorld.Sim;
using static SharedLand;

public class SharedRuins
{
    static T Of<T>(object from, string name) => (T)from.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(from)!;

    /// <summary>The empty house farthest from the middle of its village, where the stalls are: at one of those, F is for the stall.</summary>
    static House FarOut(Realm r) => Empty(r).MaxBy(x => x.Off).House;
    static IEnumerable<(House House, double Off)> Empty(Realm r) => r.Places.Where(p => p.Living).SelectMany(p => p.Vacant.Where(h => h.Complete && h.Design.Drawn).Select(h => (House: h, Off: Map.Distance(h.Pitch.Place.At, p.Centre))));

    /// <summary>The first land from this seed on with an empty house in it. Which lands have one changes with every rule of the land.</summary>
    static Host WithAnEmptyHouse(int seed, double hour)
    {
        for (int s = seed; s < seed + 12; s++) { var host = new Host(new HostOptions { Port = 0, Seed = s, Years = 2, SecondsPerHour = hour }); if (Empty(host.Realm).Any()) return host; host.Dispose(); }
        throw new InvalidOperationException("No land has an empty house.");
    }

    /// <summary>One player takes old timber from a ruin, and pays for it. Everybody sees at once what came down, and goes on seeing it so when the hour turns.</summary>
    [Theory]
    [InlineData(3)] [InlineData(6)]
    public void TimberTakenFromARuinIsGoneForEverybodyAtOnce(int seed)
    {
        using var host = WithAnEmptyHouse(seed, 6); var r = host.Realm;
        // An empty house of the village falls in, a year ago and more.
        var ruin = FarOut(r); typeof(House).GetMethod("Unroof", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(ruin, null); ruin.FellOn = r.Day - Realm.RuinLeftAlone - 2; Assert.True(ruin.FellOn >= 0); int at = r.Houses.IndexOf(ruin);
        Of<RealmFrames>(host, "_frames").HomesNow(Of<Frame>(host, "_now"));
        using var a = new Visit("127.0.0.1", host.Port); Assert.True(Until(host, new[] { a }, () => a.Now != null, 40)); using var b = new Visit("127.0.0.1", host.Port); var both = new[] { a, b }; Assert.True(Until(host, both, () => b.Now != null && a.Stands.Purse != "", 40));
        var ann = r.Settlers[a.Who]; ann.Take(Ware.Tool, 1); int stood = ruin.Standing().Count, turned = 0; Assert.Equal(stood, a.Now!.Homes[at].Standing!.Length); Assert.Equal(stood, b.Now!.Homes[at].Standing!.Length); long all = r.CountCoins();
        SharedFights.Place(host, a, ruin.Pitch.On(0, Pitch.Front + 2), ruin.Pitch.Middle); Assert.True(Until(host, both, () => a.Stands.Prompt == "F  look over the ruin", 5), a.Stands.Prompt); a.Do("use"); Knob? Take() => a.Page?.Lines.SelectMany(l => l.Knobs).Where(k => k.Id.StartsWith("taketimber")).Cast<Knob?>().FirstOrDefault(); Assert.True(Until(host, both, () => Take() is { Can: true }, 5), a.Page?.Lines[0].Text);
        // They cannot name their own price.
        a.Do("taketimber:0"); Until(host, both, () => false, 0.5); Assert.Equal(stood, ruin.Standing().Count);
        long coins = ann.Coins; long hour = host.Clock.Hour; b.Turned += f => { if (Protocol.HourOf(f) == hour) turned++; }; a.Do(Take()!.Value.Id); Assert.True(Until(host, both, () => ruin.Standing().Count < stood, 3)); int left = ruin.Standing().Count;
        Assert.True(Until(host, both, () => a.Now!.Homes[at].Standing!.Length == left && b.Now!.Homes[at].Standing!.Length == left, 2)); if (host.Clock.Hour == hour) Assert.True(turned > 0, "it was only seen when the hour turned"); if (ann.Has(Ware.Plank) > 0) Assert.True(ann.Coins < coins);
        // The hours that come do not put it back up, whether they were worked out before or after. Somebody new sees it as it stands.
        for (long from = host.Clock.Hour; host.Clock.Hour < from + 3;) { Until(host, both, () => false, 0.3); Assert.True(b.Now!.Homes[at].Standing!.Length <= left); Assert.True(a.Now!.Homes[at].Standing!.Length <= left); }
        using var c = new Visit("127.0.0.1", host.Port); Assert.True(Until(host, new[] { a, b, c }, () => c.Now != null, 40)); Assert.Equal(ruin.Standing().Count, c.Now!.Homes[at].Standing!.Length); Assert.Equal(all + r.Settlers[c.Who].Coins, r.CountCoins());
    }

    /// <summary>However the hour stands when it is done, before the next one is known, while it is being worked out or after, the timber stays taken.</summary>
    [Fact]
    public void TakenAtAnyPartOfTheHourItStaysTaken()
    {
        using var host = WithAnEmptyHouse(6, 4); var r = host.Realm; var ruin = FarOut(r); typeof(House).GetMethod("Unroof", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(ruin, null); ruin.FellOn = r.Day - Realm.RuinLeftAlone - 2; int at = r.Houses.IndexOf(ruin);
        using var a = new Visit("127.0.0.1", host.Port); var one = new[] { a }; Assert.True(Until(host, one, () => a.Now != null && a.Stands.Purse != "", 40)); var tell = typeof(Host).GetMethod("TellHomes", BindingFlags.NonPublic | BindingFlags.Instance)!; var down = typeof(House).GetMethod("TakeDown", BindingFlags.NonPublic | BindingFlags.Instance)!; var gate = Of<object>(host, "_gate"); int least = int.MaxValue;
        foreach (double part in new[] { 0.1, 0.38, 0.405, 0.42, 0.6, 0.95 })
        {
            Assert.True(Until(host, one, () => host.Clock.Part < 0.1, 12)); Assert.True(Until(host, one, () => host.Clock.Part >= part, 12)); lock (gate) { down.Invoke(ruin, new object[] { 0.05, 1 }); tell.Invoke(host, null); } int now = ruin.Standing().Count; Assert.True(now < least); least = now;
            Assert.True(Until(host, one, () => a.Now!.Homes[at].Standing?.Length == now, 2)); for (long h = host.Clock.Hour; host.Clock.Hour == h;) { Until(host, one, () => false, 0.05); Assert.Equal(now, a.Now!.Homes[at].Standing!.Length); } Until(host, one, () => false, 0.4); Assert.Equal(now, a.Now!.Homes[at].Standing!.Length);
        }
    }
}
