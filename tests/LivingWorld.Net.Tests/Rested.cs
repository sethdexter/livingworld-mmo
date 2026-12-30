using System.Reflection;
using LivingWorld.Net;
using LivingWorld.Sim;

public class Rested
{
    /// <summary>A player takes the seats, the stand at the bar and the beds the land's own people use, in the same poses, for others to see; nobody takes a place twice, and a bed in an inn is paid for.</summary>
    [Fact]
    public void APlayerSitsStandsAtTheBarAndLiesInABedAsVillagersDo()
    {
        using var host = SharedLand.Land(years: 4); using var a = new Visit("127.0.0.1", host.Port); using var b = new Visit("127.0.0.1", host.Port); var both = new[] { a, b };
        Assert.True(SharedLand.Until(host, both, () => a.Now != null && b.Now != null, 60), a.Gone);
        var frames = (RealmFrames)typeof(Host).GetField("_frames", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(host)!; var r = host.Realm; var inn = r.Works.First(w => w is { Done: true, Plan: "inn" or "waystation", Owner: >= 0 });
        Perch Free(Rests kind) => frames.Perches(inn.Place.At).First(p => p.Kind == kind && !frames.IsTaken(p, a.Now!, 0));
        void Stands(Visit v, Perch p) { var by = new Point(p.At.X + 0.1, p.At.Y); SharedFights.Place(host, v, by, p.At); var g = SharedFights.Guest(host, v); g.GetType().GetField("Up")!.SetValue(g, p.Up > 2 ? 3.16f : 0.16f); }
        bool Sees(Does does, Perch p) => b.About.Values.Any(s => s.Does == does && p.Is(new(s.X, s.Y), s.Up));
        foreach (var (kind, prompt, does) in new[] { (Rests.Seat, "sit down", Does.Seated), (Rests.Bar, "stand at the bar", Does.Talk) })
        {
            var p = Free(kind); Stands(a, p); Stands(b, p with { At = new(p.At.X, p.At.Y + 4) }); Assert.True(SharedLand.Until(host, both, () => a.Stands.Prompt.Contains(prompt)), $"{kind}: {a.Stands.Prompt} {p} from {a.At}");
            a.Do("use"); Assert.True(SharedLand.Until(host, both, () => a.Stands.Doing == Busy.Sit));
            // Two seats of one bench are as near as each other: it is one of them.
            p = frames.Perches(inn.Place.At).First(q => q.Kind == kind && Map.Distance(q.At, a.Stands.Lies) < 0.1); Assert.True(SharedLand.Until(host, both, () => Sees(does, p)), string.Join(", ", b.About.Values.Select(s => $"{s.Does} {s.X:0.0} {s.Y:0.0}")) + p);
            Assert.True(frames.IsTaken(p, a.Now!, 0)); Stands(a, p with { At = new(p.At.X + 3, p.At.Y) }); Assert.True(SharedLand.Until(host, both, () => a.Stands.Doing == Busy.None && !Sees(does, p)));
        }
        var me = Of(host, a); var bed = Free(Rests.Bed); Stands(a, bed); Stands(b, bed with { At = new(bed.At.X, bed.At.Y + 6) });
        Assert.True(SharedLand.Until(host, both, () => a.Stands.Prompt.Contains("rent one")), a.Stands.Prompt); a.Do("use"); Assert.False(SharedLand.Until(host, both, () => a.Stands.Doing != Busy.None, 1));
        typeof(Settler).GetProperty("Bed")!.GetSetMethod(true)!.Invoke(me, new object[] { inn.Owner }); Assert.True(SharedLand.Until(host, both, () => a.Stands.Prompt.Contains("lie down")), a.Stands.Prompt);
        a.Do("use"); Assert.True(SharedLand.Until(host, both, () => a.Stands.Doing == Busy.Lie && b.About.Values.Any(s => s.Does == Does.Sleep && s.Up > 3.5 && Map.Distance(new(s.X, s.Y), bed.At) < 0.6))); Assert.Equal("Asleep in a bed", a.Stands.Sleep.Where); Assert.True(me.LiesAtHome); a.Do("lie"); Assert.True(SharedLand.Until(host, both, () => a.Stands.Doing == Busy.None));
    }
    static Settler Of(Host host, Visit v) { var g = SharedFights.Guest(host, v); return ((Dealings)g.GetType().GetField("Deals")!.GetValue(g)!).Me; }
}
