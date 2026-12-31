using System.Reflection;
using LivingWorld.Net;
using LivingWorld.Sim;
using static SharedLand;
using static SharedFights;

public class Thefts
{
    static T Of<T>(object from, string name) => (T)from.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(from)!;

    /// <summary>A player stands by where one of the land steals from another and is seen at it: they hear the cry. Whoever gets away goes off with a sack or a bag in plain view.</summary>
    [Fact]
    public void AVillagersTheftIsSeenAndHeard()
    {
        using var host = new Host(new HostOptions { Port = 0, Seed = 3, Years = 4, SecondsPerHour = 20 }); var frames = Of<RealmFrames>(host, "_frames"); int n = -1; Frame Now() => Of<Frame>(host, "_now");
        // On to the hour before somebody gets away with it, before anybody has joined; and then it is seen after all. By day: a night thief who lives next door is indoors again in a moment.
        for (int h = 0; h < 24 * 60 && n < 0; h++) { var f = frames.Next(); n = frames.Thievings.ToList().FindIndex(t => t.What.Day == f.Day && (int)t.At - 1 == f.Hour && !t.What.Taken && t.What.What != Lift.Larder); if (n >= 0) typeof(Host).GetField("_now", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(host, f); }
        Assert.True(n >= 0, "nobody stole anything"); var t = frames.Thievings[n]; if (t.What.SeenBy < 0) ((List<RealmFrames.Thieving>)frames.Thievings)[n] = t = t with { What = t.What with { SeenBy = t.What.Mark >= 0 ? t.What.Mark : t.What.Thief } };
        using var a = new Visit("127.0.0.1", host.Port); var one = new[] { a }; var heard = new List<string>(); a.Spoke += (_, _, text) => heard.Add(text); Assert.True(Until(host, one, () => a.Now != null && a.Stands.Purse != "", 60), a.Gone); Place(host, a, new(t.Where.X + 3, t.Where.Y + 3)); bool bears = false;
        Assert.True(Until(host, one, () => { bears |= a.About.Values.Any(s => s.Hold == Hold.TaxBag || s.Slung.Load == Shouldered.Sack); return bears && heard.Count(h => h.Contains("hief") || h.Contains("ours") || h.Contains("saw that")) > 0; }, 60), $"{t.What} at {t.At:0.00}, now {Now().Hour}, bears {bears}, heard {string.Join(" / ", heard)}");
    }
}
