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
    public void WalkingInOnStrangersAlarmsAndAngersThem()
    {
        using var host = new Host(new HostOptions { Port = 0, Years = 3, SecondsPerHour = 600, Kin = true }); using var a = new Visit("127.0.0.1", host.Port); var one = new[] { a }; Assert.True(Until(host, one, () => a.Now != null && a.Stands.Purse != "", 60), a.Gone);
        var r = host.Realm; var me = r.Settlers[^1]; var pace = Of<HostOptions>(host, "_o"); (House Home, Point At, int Soul) found = default;
        pace.SecondsPerHour = 0.5; Assert.True(Until(host, one, () =>
        {
            var now = Of<Frame>(host, "_now"); if (now.Hour is < 17 or > 20) return false;
            for (int i = 0; i < now.Count; i++)
            {
                ref readonly var w = ref now.Walkers[i]; if (w.At(0.1, out _, out _, out _) || !w.Inside(0.1, 0, out var nook, out _) || nook.Pose == Pose.Sleeps || r.Souls[w.Id].Years(r.Day) < 16) continue;
                if (r.Houses.Find(h => h is { Household: >= 0, Stage: House.Finished } && h.Household != r.KinOf(me)?.Id && h.Pitch.Covers(nook.At)) is { } home) { found = (home, nook.At, w.Id); return true; }
            }
            return false;
        }, 60)); pace.SecondsPerHour = 600;
        var heard = new List<string>(); a.Spoke += (_, _, text) => heard.Add(text); int mine = r.PersonOf(me)!.Id; double Regard() => r.Families[found.Home.Household].Members.Concat(new[] { found.Soul }).Distinct().Sum(i => r.FeelingAbout(r.Souls[i], mine)); double before = Regard();
        Place(host, a, found.At);
        Assert.True(Until(host, one, () => heard.Count > 0 && Regard() < before, 8), $"{string.Join(" / ", heard)} {before} {Regard()} {r.Souls[found.Soul].Years(r.Day)}");
    }
}
