using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>Where the builder has said which squares have walls between them: a floor is walked over, a wall gone round, a doorway gone through.</summary>
public class Walls
{
    static Realm Grown(int seed, int years) { var r = new Realm(new RealmOptions { Seed = seed }); r.RunDays(years * World.DaysPerYear); return r; }
    static readonly (Point A, Point B)[] None = Array.Empty<(Point, Point)>();
    static Point Mid(Point p) => new(Math.Floor(p.X / 2) * 2 + 1, Math.Floor(p.Y / 2) * 2 + 1);
    static IEnumerable<Point> Round(Point p) => new[] { new Point(p.X + 2, p.Y), new Point(p.X - 2, p.Y), new Point(p.X, p.Y + 2), new Point(p.X, p.Y - 2) };
    /// <summary>A wall along every side of these squares that looks away from a spot in their midst, or along the row to where a square is missing.</summary>
    static (Point A, Point B)[] Outer(IReadOnlyCollection<Point> squares, Point from)
    {
        double Far(Point p) => Math.Max(Math.Abs(p.X - from.X), Math.Abs(p.Y - from.Y)); var set = new HashSet<Point>(squares);
        return squares.SelectMany(p => Round(p).Where(q => !set.Contains(q) && Far(q) >= Far(p)).Select(q => (p, q))).ToArray();
    }
    /// <summary>True if the walls would still shut them in after two days on the floors alone: a household adds to its house and neighbours give ground up, so what holds today may not then. The same land, run on by itself, says.</summary>
    static bool StillTwoDaysOn(Realm r, Settler who, Family f, List<Point> ring, Point mid)
    {
        var kept = Keeping.Read(Keeping.Write(new Kept { Land = new RealmFrames(r), You = who })); var ahead = kept.Land.Realm; ahead.SetBuilt(kept.You!, ring.ToArray(), None); ahead.StepDay(); ahead.StepDay();
        return ahead.Hindered(kept.You!, f.Id) == null && ahead.WouldBeInTheWay(kept.You!, ring.ToArray(), Outer(ring, mid)) is { } said && said.Contains("shut") && said.Contains(ahead.NameOf(ahead.Families[f.Id]));
    }
    /// <summary>A household that a ring of squares round its house would shut in if each were a wall, the ring, and the middle of it.</summary>
    static (Realm R, Settler Who, Family F, List<Point> Ring, Point Middle) ShutIn(int from)
    {
        for (int seed = from; seed < from + 6; seed++)
        {
            var r = Grown(seed, 2); var who = r.Settle(100_000);
            foreach (var s in r.Places.Where(p => p.Living)) foreach (int i in s.Families)
            {
                var f = r.Families[i]; if (f.Gone || f.Members.Count == 0) continue; var mid = Mid(r.HomeOf(f));
                foreach (int out_ in new[] { 3, 4, 5, 6, 7, 8 })
                {
                    var ring = new List<Point>(); for (int y = -out_; y <= out_; y++) for (int x = -out_; x <= out_; x++) if (Math.Max(Math.Abs(x), Math.Abs(y)) == out_ && new Point(mid.X + 2 * x, mid.Y + 2 * y) is var p && r.WhyNotBuild(who, p) == null) ring.Add(p);
                    if (ring.Count < 4 || r.WouldBeInTheWay(who, ring.ToArray()) is not { } said || !said.Contains("shut") || !said.Contains(r.NameOf(f))) continue;
                    // With walls along the far side only they are shut in as well, and nobody else is named before them.
                    if (r.WouldBeInTheWay(who, ring.ToArray(), Outer(ring, mid)) is { } walled && walled.Contains("shut") && walled.Contains(r.NameOf(f)) && StillTwoDaysOn(r, who, f, ring, mid)) return (r, who, f, ring, mid);
                }
            }
        }
        throw new Xunit.Sdk.XunitException("no household could be walled in");
    }

    [Fact]
    public void AFloorIsInNobodysWayAndAWallRoundTheSameSquaresIs()
    {
        var (r, who, f, ring, mid) = ShutIn(1); var squares = ring.ToArray(); var walls = Outer(ring, mid);
        // Floors only: nobody would feel it, and nobody does. The ground is taken all the same.
        Assert.Null(r.WouldBeInTheWay(who, squares, None)); r.SetBuilt(who, squares, None); var st = r.SteadOf(who)!; Assert.True(st.Said); Assert.Empty(st.Shut); r.StepDay(); r.StepDay();
        Assert.Null(r.Hindered(who, f.Id)); Assert.Equal(0, f.GoesRound); Assert.Empty(r.PulledDown(who)); Assert.Equal(ring.Count, st.Cells.Count); Assert.NotNull(r.WhyNotBuild(r.Settle(0), ring[0]));
        // The same squares with a wall along their far side: shut in, and they pull down what is in their way the same day. Only squares with a wall they had to get through.
        string? said = r.WouldBeInTheWay(who, squares, walls); Assert.NotNull(said); Assert.Contains("shut", said); r.SetBuilt(who, squares, walls); Assert.Equal(walls.Length, st.Shut.Count); r.StepDay();
        var h = r.Hindered(who, f.Id); Assert.NotNull(h); Assert.True(h!.Told); var down = r.PulledDown(who); Assert.InRange(down.Count, 1, ring.Count - 1); Assert.All(down, p => Assert.Contains(walls, e => e.A == p));
        // Their way is open from then on, though the caller's list still names the walls.
        r.SetBuilt(who, squares, walls); r.StepDay(); h = r.Hindered(who, f.Id); Assert.True(h == null || !h.Shut); Assert.Equal(r.CoinsBrought, r.CountCoins());
        // Said no more, every square counts as a wall again, as before anybody could say.
        r.MakeGood(who, f.Id); r.ClearedAway(who); r.SetBuilt(who, Array.Empty<Point>()); r.StepDay(); Assert.Contains("shut", r.WouldBeInTheWay(who, squares));
    }

    [Fact]
    public void PeopleWalkOverAFloorRoundAWallAndThroughADoorway()
    {
        var r = Grown(1, 2); var who = r.Settle(1000); var s = r.Places.Where(p => p.Living).OrderByDescending(p => p.People).First(); Point[]? block = null;
        // Nine squares in a row with free ground on both sides, by the village.
        for (int i = 0; i < 2000 && block == null; i++)
        {
            var o = Mid(new Point(s.Centre.X + (14 + i * 0.1) * Math.Cos(i * 2.4), s.Centre.Y + (14 + i * 0.1) * Math.Sin(i * 2.4)));
            var all = Enumerable.Range(0, 45).Select(k => new Point(o.X + 2 * (k % 9), o.Y + 2 * (k / 9))).ToArray(); if (all.All(p => s.Streets.Knows(p) && r.WhyNotBuild(who, p) == null) && s.Streets.Way(all[4], all[40]).Count == 2) block = all;
        }
        Assert.True(block != null, "no free ground by the village"); var row = block![18..27]; Point a = block[13], b = block[31]; double Walk() => TownPlan.Length(s.Streets.Way(a, b));
        var wall = row.Select(p => (p, new Point(p.X, p.Y + 2))).ToArray(); double open = Walk(); Assert.Equal(4, open, 3);
        // Nobody has said: every square stands in the way, and they go round the end of the row.
        r.SetBuilt(who, row); double solid = Walk(); Assert.True(solid > open + 8, $"{solid:0.0} m against {open:0.0} m");
        // A floor: straight over it. A wall along it: round. A doorway in the middle: through. And a wall told the other way round is the same wall.
        r.SetBuilt(who, row, None); Assert.Equal(open, Walk(), 3); r.SetBuilt(who, row, wall); double round = Walk(); Assert.True(round > open + 8, $"{round:0.0} m against {open:0.0} m");
        r.SetBuilt(who, row, wall.Where(e => e.p != row[4]).ToArray()); Assert.Equal(open, Walk(), 3);
        r.SetBuilt(who, row, wall.Select(e => (new Point(e.Item2.X + 0.4, e.Item2.Y - 0.3), e.p)).ToArray()); Assert.Equal(round, Walk(), 3); Assert.Equal(9, r.SteadOf(who)!.Shut.Count);
        // What is not two squares side by side is no wall.
        r.SetBuilt(who, row, new[] { (row[0], row[5]), (row[0], row[0]) }); Assert.Empty(r.SteadOf(who)!.Shut); Assert.Equal(open, Walk(), 3);
    }

    [Fact]
    public void AChestIsWalledInByItsRoom()
    {
        var r = Grown(1, 2); var who = r.Settle(5000); var s = r.Places.Where(p => p.Living).OrderByDescending(p => p.People).First(); Point[]? nine = null;
        for (int i = 0; i < 900 && nine == null; i++) { var o = Mid(new Point(s.Centre.X + (10 + i * 0.2) * Math.Cos(i * 2.4), s.Centre.Y + (10 + i * 0.2) * Math.Sin(i * 2.4))); var all = Enumerable.Range(0, 9).Select(k => new Point(o.X + 2 * (k % 3), o.Y + 2 * (k / 3))).ToArray(); if (all.All(p => r.WhyNotBuild(who, p) == null) && r.WouldBeInTheWay(who, all) == null) nine = all; }
        Assert.NotNull(nine); var mid = nine![4]; r.SetBuilt(who, nine); who.Take(Ware.Plank, Realm.PlanksForAChest); if (who.Has(Ware.Hammer) < 1) who.Take(Ware.Hammer, 1); var c = r.MakeChest(who, mid); Assert.NotNull(c);
        // Nobody has said where the walls are: as before, by what stands round it. Floors only: in the open.
        Assert.Equal(1, r.Within(c!)); r.SetBuilt(who, nine, None); Assert.Equal(0, r.Within(c!)); Assert.Equal(0, r.Hard(c!));
        // Walls all round the nine squares, then with a doorway, then a closet round the chest itself, then the closet with one side open.
        var outer = Outer(nine, mid); Assert.Equal(12, outer.Length); r.SetBuilt(who, nine, outer); Assert.Equal(1, r.Within(c!)); Assert.Equal(0.5, r.Hard(c!), 6);
        r.SetBuilt(who, nine, outer[1..]); Assert.InRange(r.Within(c!), 0.6, 0.95); var closet = Round(mid).Select(q => (mid, q)).ToArray();
        r.SetBuilt(who, nine, closet); Assert.Equal(1, r.Within(c!)); r.SetBuilt(who, nine, closet[1..]); Assert.Equal(0.75, r.Within(c!), 6);
        // A lean-to: one wall behind it.
        r.SetBuilt(who, nine, closet[..1]); Assert.Equal(0.25, r.Within(c!), 6);
    }

    [Fact]
    public void WallsAreSavedWithTheLand()
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 2 })); var r = frames.Realm; var you = r.Settle(4000); frames.Skip(24 * 200 + 9); var s = r.Places.Where(p => p.Living).OrderByDescending(p => p.People).First(); Point[]? nine = null;
        for (int i = 0; i < 900 && nine == null; i++) { var o = Mid(new Point(s.Centre.X + (10 + i * 0.2) * Math.Cos(i * 2.4), s.Centre.Y + (10 + i * 0.2) * Math.Sin(i * 2.4))); var all = Enumerable.Range(0, 9).Select(k => new Point(o.X + 2 * (k % 3), o.Y + 2 * (k / 3))).ToArray(); if (all.All(p => r.WhyNotBuild(you, p) == null) && r.WouldBeInTheWay(you, all) == null) nine = all; }
        Assert.NotNull(nine); var walls = Outer(nine!, nine![4])[1..]; r.SetBuilt(you, nine, walls); you.Take(Ware.Plank, Realm.PlanksForAChest); if (you.Has(Ware.Hammer) < 1) you.Take(Ware.Hammer, 1); var c = r.MakeChest(you, nine[4]); Assert.NotNull(c);
        var land = new Kept { Land = frames, Shown = frames.Next(), Seed = 2, You = you, At = nine[4], Afoot = true }; var again = Keeping.Read(Keeping.Write(land)).Land.Realm; var st = Assert.Single(again.Steads);
        Assert.True(st.Said); Assert.Equal(walls.Length, st.Shut.Count); Assert.Equal(r.SteadOf(you)!.Shut, st.Shut); Assert.Equal(r.Within(c!), again.Within(again.Chests[0]), 9);
        // And the land goes on the same from either.
        var here = again.Places[s.Id]; Point a = new(nine[1].X, nine[1].Y - 4), b = new(nine[7].X, nine[7].Y + 4); Assert.Equal(TownPlan.Length(s.Streets.Way(a, b)), TownPlan.Length(here.Streets.Way(a, b)), 6);
    }
}
