using System.Reflection;
using LivingWorld.Net;
using LivingWorld.Sim;
using static SharedLand;
using static SharedFights;

public class Intruder
{
    static T Of<T>(object from, string name) => (T)from.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(from)!;

    /// <summary>A stranger steps into a home with its people in it. They cry out and think the worse of them.</summary>
    [Fact]
    public void WalkingInOnStrangersAlarmsAndAngersThem() => StepsIn(false);

    /// <summary>One who has asked and been told yes steps in, and nobody minds.</summary>
    [Fact]
    public void WhoeverWasAskedInAlarmsNobody() => StepsIn(true);

    /// <summary>Somebody on a home's ground but outside its walls is not in the house.</summary>
    [Fact]
    public void StandingOutsideTheWallAlarmsNobody() => StepsIn(false, outside: true);

    void StepsIn(bool asked, bool outside = false)
    {
        using var host = new Host(new HostOptions { Port = 0, Years = 3, SecondsPerHour = 600, Kin = true }); using var a = new Visit("127.0.0.1", host.Port); var one = new[] { a }; Assert.True(Until(host, one, () => a.Now != null && a.Stands.Purse != "", 60), a.Gone);
        var walls = Of<object>(host, "_houses"); var inside = walls.GetType().GetMethod("Inside")!;
        var r = host.Realm; bool In(House h, Point p) => (bool)inside.Invoke(walls, new object[] { r.Houses.IndexOf(h), p, Of<Frame>(host, "_now") })!;
        // Ground of a home's plot that is out of doors. Some homes fill theirs and have none.
        Point? Yard(House h, Point near) => (from x in Enumerable.Range(-20, 41) from z in Enumerable.Range(-20, 41) let p = h.Pitch.On(x * 0.5, z * 0.5) where h.Pitch.Covers(p, -0.3) && !In(h, p) orderby Map.Distance(p, near) select (Point?)p).FirstOrDefault();
        var me = r.Settlers[^1]; bool wantsYard = outside; var pace = Of<HostOptions>(host, "_o"); (House Home, Point At, int Soul) found = default;
        pace.SecondsPerHour = 0.5; Assert.True(Until(host, one, () =>
        {
            var now = Of<Frame>(host, "_now"); if (now.Hour is < 17 or > 20) return false;
            for (int i = 0; i < now.Count; i++)
            {
                ref readonly var w = ref now.Walkers[i]; if (w.At(0.1, out _, out _, out _) || !w.Inside(0.1, 0, out var nook, out _) || nook.Pose == Pose.Sleeps || r.Souls[w.Id].Years(r.Day) < 16) continue;
                if (r.Houses.Find(h => h is { Household: >= 0, Stage: House.Finished } && h.Household != r.KinOf(me)?.Id && h.Pitch.Covers(nook.At)) is { } home && (!wantsYard || Yard(home, nook.At) != null)) { found = (home, nook.At, w.Id); return true; }
            }
            return false;
        }, 60)); pace.SecondsPerHour = 600;
        var heard = new List<string>(); a.Spoke += (_, _, text) => heard.Add(text); int mine = r.PersonOf(me)!.Id; double Regard() => r.Families[found.Home.Household].Members.Concat(new[] { found.Soul }).Distinct().Sum(i => r.FeelingAbout(r.Souls[i], mine)); double before = Regard();
        if (asked)
        {
            var guests = (System.Collections.IDictionary)typeof(Host).GetField("_guests", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(host)!; var guest = guests.Values.Cast<object>().Single(); var deals = guest.GetType().GetField("Deals")?.GetValue(guest) ?? guest.GetType().GetProperty("Deals")!.GetValue(guest)!;
            int asks = r.Families[found.Home.Household].Members.First(m => r.Souls[m].Grown(r.Day));
            lock (Of<object>(host, "_gate")) deals.GetType().GetMethod("AskIn", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(deals, new object[] { asks });
            Assert.True((bool)deals.GetType().GetMethod("LetIn")!.Invoke(deals, new object[] { found.Home.Household })!, $"hour {Of<Frame>(host, "_now").Hour}"); Place(host, a, found.At); Until(host, one, () => false, 8); Assert.Equal(before, Regard()); return;
        }
        if (outside)
        {
            Assert.True(In(found.Home, found.At));
            var yard = Yard(found.Home, found.At)!.Value;
            Place(host, a, yard); Until(host, one, () => false, 8); Assert.False(In(found.Home, a.At)); Assert.Empty(heard); Assert.Equal(before, Regard()); return;
        }
        Place(host, a, found.At);
        Assert.True(Until(host, one, () => heard.Count > 0 && Regard() < before, 8), $"{string.Join(" / ", heard)} {before} {Regard()} {r.Souls[found.Soul].Years(r.Day)}");
    }
}
