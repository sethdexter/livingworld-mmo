using System.Reflection;
using LivingWorld.Net;
using LivingWorld.Sim;

public class StruckAtRest
{
    static T Of<T>(object from, string field) => (T)from.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance)!.GetValue(from)!;

    /// <summary>Whoever sits or lies under a roof is hurt by a blow like anybody else, villager or player, and not through the wall.</summary>
    [Fact]
    public void WhoeverSitsOrLiesDownCanBeHurt()
    {
        using var host = SharedLand.Land(years: 4); using var a = new Visit("127.0.0.1", host.Port); using var b = new Visit("127.0.0.1", host.Port); var both = new[] { a, b }; var r = host.Realm;
        Assert.True(SharedLand.Until(host, both, () => a.Now != null && b.Now != null && a.Stands.Purse != "", 60), a.Gone); r.Settlers[a.Who].GiveArm(); a.Do("arm"); Assert.True(SharedLand.Until(host, both, () => a.Stands.Arm == Arm.Axe));
        var frames = Of<RealmFrames>(host, "_frames"); var now = Of<Frame>(host, "_now"); var walls = Of<HouseWalls>(host, "_houses"); walls.Take(now.Homes);
        float storey = 0.16f; void Stand(Visit v, Point at, Point look) { SharedFights.Place(host, v, at, look); var g = SharedFights.Guest(host, v); g.GetType().GetField("Up")!.SetValue(g, storey); }
        static float To(Point p, Point q) => (float)Math.Atan2(q.Y - p.Y, q.X - p.X);
        // Spots round a place with no wall between, or with one.
        IEnumerable<Point> Round(Point p, double off, bool walled) => Enumerable.Range(0, 24).Select(k => new Point(p.X + off * Math.Cos(k * Math.PI / 12), p.Y + off * Math.Sin(k * Math.PI / 12))).Where(q => walls.Between(q, p, storey) == walled);

        int hit = 0, spared = 0;
        foreach (var pose in new[] { Pose.Sits, Pose.Sleeps })
        {
            var (i, seat) = Enumerable.Range(0, now.Count).Where(i => now.Walkers[i] is { Look: Look.Commoner, Job: not Job.Guard } w && r.Souls[w.Id] is { Alive: true, Clan: < 0, Gang: < 0, Family: >= 0 } p && p.Years(r.Day) is > 20 and < 50)
                .SelectMany(i => frames.Perches(r.HomeOf(r.Families[r.Souls[now.Walkers[i].Id].Family])).Where(p => Map.Distance(p.At, r.HomeOf(r.Families[r.Souls[now.Walkers[i].Id].Family])) < 6 && p.Kind == Rests.Bed && Round(p.At, 1, false).Any()).Select(p => (i, p))).First(); storey = seat.Up > 2 ? 3.16f : 0.16f; if (pose == Pose.Sits) seat = seat with { Up = storey };
            var one = r.Souls[now.Walkers[i].Id]; one.Health = 1;
            void AtRest() => now.Walkers[i] = new Walker { Id = one.Id, Look = Look.Commoner, Job = now.Walkers[i].Job, From = seat.At, To = seat.At, HiddenBefore = true, HiddenAfter = true, Indoors = true, FallsAt = 2, Nooks = new() { new Nook(0, seat.At, seat.Up, seat.Facing, pose, false) } };
            foreach (var outside in Round(seat.At, 1.4, true).Take(1)) { AtRest(); Stand(a, outside, seat.At); a.Strike(To(outside, seat.At)); SharedLand.Until(host, both, () => false, 1.5); Assert.Equal(1, one.Health); spared++; }
            AtRest(); var by = Round(seat.At, 1, false).First(); Stand(a, by, seat.At); a.Strike(To(by, seat.At)); Assert.True(SharedLand.Until(host, both, () => one.Health < 1, 3), $"{pose}: not hurt"); hit++;
            // They get up where they are at home, on the floor and still to be seen, and can be struck again.
            Assert.True(now.Walkers[i].Inside(host.Clock.Part, 0, out var up, out _)); Assert.NotEqual(pose, up.Pose); Assert.InRange(up.Up, storey - 0.1, storey + 0.1); double had = one.Health; SharedLand.Until(host, both, () => false, 1); a.Strike(To(by, seat.At)); Assert.True(SharedLand.Until(host, both, () => one.Health < had, 3), $"{pose}: not hurt again");
        }
        Assert.Equal(2, hit); Assert.True(spared > 0);

        storey = 0.16f; now = Of<Frame>(host, "_now");
        // A player is where the bench is, and no longer where they stood before they sat down on it.
        for (int i = 0; i < now.Count; i++) now.Walkers[i].Nooks = null;      // nobody else in the inn to be in the way of it
        var inn = r.Works.First(w => w is { Done: true, Plan: "inn" or "waystation", Owner: >= 0 }); var (bench, from, there) = frames.Perches(inn.Place.At).Where(p => p.Kind == Rests.Seat && p.Up < 1 && !frames.IsTaken(p, now, 0))
            .SelectMany(p => Round(p.At, 0.9, false).Where(f => frames.Perches(p.At).Where(q => q.Kind == Rests.Bar).All(q => Map.Distance(q.At, f) > 0.95)).Select(f => (p, f, new Point(2 * p.At.X - f.X, 2 * p.At.Y - f.Y)))).First(x => !walls.Between(x.Item3, x.p.At, 0.16));
        Stand(a, new(there.X + 60, there.Y), bench.At); Stand(b, from, bench.At); Assert.True(SharedLand.Until(host, both, () => b.Stands.Prompt.Contains("sit down")), b.Stands.Prompt); b.Do("use"); Assert.True(SharedLand.Until(host, both, () => b.Stands.Doing == Busy.Sit)); bool struck = false; b.Felt += f => struck |= f == Blow.Struck;
        var sits = b.Stands.Lies; double far = Combat.Of(Arm.Axe).Reach - 0.1; double t = Math.Atan2(sits.Y - from.Y, sits.X - from.X); var opposite = new Point(sits.X + far * Math.Cos(t), sits.Y + far * Math.Sin(t)); if (walls.Between(opposite, sits, 0.16)) opposite = there;
        // Winded by the blows before, they strike as soon as they have the breath.
        Stand(a, opposite, sits); Assert.True(SharedLand.Until(host, both, () => { a.Strike(To(opposite, sits)); return struck; }, 10), $"the seated player is not hurt from {Map.Distance(opposite, sits):0.0} m");
    }
}
