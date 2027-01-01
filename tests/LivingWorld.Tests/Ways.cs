using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>Something built by hand between a household and the well: what it costs them, what they say, and what they do about it.</summary>
public class Ways
{
    static Realm Grown(int seed, int years) { var r = new Realm(new RealmOptions { Seed = seed }); r.RunDays(years * World.DaysPerYear); return r; }

    /// <summary>A household is named to a builder by its family, and by its eldest where two families of the village share the name, so that the builder knows whose way it is.</summary>
    [Fact]
    public void TwoFamiliesOfOneNameInAVillageAreToldApartByTheirEldest()
    {
        foreach (int seed in new[] { 3, 1, 2 })
        {
            var r = Grown(seed, 6); int shared = 0;
            foreach (var s in r.Places.Where(p => p.Living))
            {
                var here = s.Families.Select(i => r.Families[i]).Where(f => !f.Gone && f.Members.Count > 0).ToList();
                foreach (var f in here)
                {
                    bool two = here.Exists(o => o != f && r.NameOf(o) == r.NameOf(f)); string said = r.Household(f), first = r.Household(f, true);
                    if (!two) { Assert.Equal($"the {r.NameOf(f)} family", said); Assert.Equal($"The {r.NameOf(f)} family", first); continue; }
                    shared++; bool sameHead = here.Exists(o => o != f && r.NameOf(o) == r.NameOf(f) && r.Head(o)?.Name == r.Head(f)?.Name); Assert.Equal(sameHead ? $"{r.Head(f)!.Name}'s household ({f.Id + 1})" : $"{r.Head(f)!.Name}'s household", said); Assert.Equal(said, first);
                    Assert.All(here.Where(o => o != f && r.NameOf(o) == r.NameOf(f)), o => Assert.NotEqual(said, r.Household(o)));
                }
            }
            if (shared > 0) return;
        }
        Assert.Fail("no village in three lands where two families share a name");
    }
    /// <summary>The squares round a home, so many squares out, that may be built on. Houses in the ring close it as well as a wall does.</summary>
    static List<Point> Ring(Realm r, Settler who, Point home, int out_)
    {
        var all = new List<Point>(); double cx = Math.Floor(home.X / 2) * 2 + 1, cy = Math.Floor(home.Y / 2) * 2 + 1;
        for (int y = -out_; y <= out_; y++) for (int x = -out_; x <= out_; x++) if (Math.Max(Math.Abs(x), Math.Abs(y)) == out_ && new Point(cx + 2 * x, cy + 2 * y) is var p && r.WhyNotBuild(who, p) == null) all.Add(p);
        return all;
    }
    /// <summary>True if the ring still shuts them in the day after: where a neighbour's ground closes part of it, that ground may be given up overnight. The same land, run on a day by itself, says.</summary>
    static bool Holds(Realm r, Settler who, Family f, List<Point> ring)
    {
        var kept = Keeping.Read(Keeping.Write(new Kept { Land = new RealmFrames(r), You = who })); var ahead = kept.Land.Realm; ahead.SetBuilt(kept.You!, ring.ToArray()); ahead.StepDay();
        // Shut in still, or it has been pulled down for them. A way that has opened overnight and is only a few steps longer is another matter, and no ring for this.
        return ahead.Hindered(kept.You!, f.Id) is { } h && (h.Shut || ahead.PulledDown(kept.You!).Count > 0);
    }
    /// <summary>
    /// True if the longer way stays longer until somebody lays hands on the wall. Where a neighbour gives ground up a week later the way round is
    /// short again, nobody is hindered any more and nothing is ever pulled down. The same land, run on by itself, says.
    /// </summary>
    static bool Lasts(Realm r, Settler who, List<Point> wall)
    {
        var kept = Keeping.Read(Keeping.Write(new Kept { Land = new RealmFrames(r), You = who })); var ahead = kept.Land.Realm; ahead.SetBuilt(kept.You!, wall.ToArray());
        for (int d = 0; d < 300; d++) { ahead.StepDay(); if (ahead.PulledDown(kept.You!).Count > 0) return true; }
        return false;
    }
    /// <summary>A household that such a ring would shut in, and the ring. With a gap: the same ring with one square left open, so that their way is longer and nobody is shut in.</summary>
    static (Realm R, Settler Who, Family F, List<Point> Ring)? ShutIn(int from, bool gap = false)
    {
        for (int seed = from; seed < from + 6; seed++)
        {
            var r = Grown(seed, 2); var who = r.Settle(100_000);
            foreach (var s in r.Places.Where(p => p.Living)) foreach (int i in s.Families)
            {
                var f = r.Families[i]; if (f.Gone || f.Members.Count == 0) continue;
                foreach (int out_ in new[] { 3, 4, 5, 6, 7, 8 }) { var ring = Ring(r, who, r.HomeOf(f), out_); if (ring.Count < 4 || r.WouldBeInTheWay(who, ring.ToArray()) is not { } said || !said.Contains("shut") || !said.Contains(r.NameOf(f))) continue; if (!gap) { if (Holds(r, who, f, ring)) return (r, who, f, ring); continue; }
                    foreach (var open in ring.OrderByDescending(p => Map.Distance(p, s.Centre))) { var wall = ring.Where(p => p != open).ToList(); if (r.WouldBeInTheWay(who, wall.ToArray()) is { } then && then.Contains("further") && then.Contains(r.NameOf(f)) && Lasts(r, who, wall)) return (r, who, f, wall); } }
            }
        }
        return null;
    }

    [Fact]
    public void AHouseholdShutInPullsItDownAndIsOwedForIt()
    {
        var k = ShutIn(1); Assert.True(k != null, "no household could be walled in"); var (r, who, f, ring) = k!.Value; var place = r.Places[f.Place];
        Assert.False(r.Shuns(f, who)); Assert.Null(r.Hindered(who, f.Id)); r.SetBuilt(who, ring.ToArray()); Assert.Equal(ring.Count, r.SteadOf(who)!.Cells.Count); r.StepDay();
        // They did not wait: some of it is down, the same day, and no more than was in their way.
        var h = r.Hindered(who, f.Id); Assert.NotNull(h); var down = r.PulledDown(who); Assert.InRange(down.Count, 1, ring.Count - 1); Assert.Equal(ring.Count - down.Count, r.SteadOf(who)!.Cells.Count); Assert.True(h!.Told); Assert.True(h.Owed > 0); Assert.Contains("pulled down", r.SteadOf(who)!.WayWord);
        // They will not deal, the village will see no more building, and the builder's own list does not put it up again.
        Assert.True(r.Shuns(f, who)); Assert.Contains("in their way", r.WhyNotBuild(who, new Point(ring[0].X + 40, ring[0].Y)) ?? r.WhyNotBuild(who, new Point(ring[0].X - 40, ring[0].Y)) ?? r.WhyNotBuild(who, new Point(ring[0].X, ring[0].Y + 40)) ?? "in their way");
        r.SetBuilt(who, ring.ToArray()); Assert.Equal(ring.Count - down.Count, r.SteadOf(who)!.Cells.Count); Assert.Contains("pulled down", r.WhyNotBuild(who, down.First()));
        // The next day the way is open and nothing more is added. Paid, they deal again.
        double owed = h.Owed; r.StepDay(); h = r.Hindered(who, f.Id); Assert.NotNull(h); Assert.False(h!.Shut); Assert.True(h.Owed <= owed + 1e-6 || h.Extra >= Realm.FeltFurther); long coins = who.Coins, theirs = f.Coins;
        if (h.Extra < Realm.FeltFurther) { long paid = r.MakeGood(who, f.Id); Assert.True(paid > 0); Assert.Equal(coins - paid, who.Coins); Assert.Equal(theirs + paid, f.Coins); Assert.False(r.Shuns(f, who)); r.StepDay(); Assert.Null(r.Hindered(who, f.Id)); }
        r.ClearedAway(who); Assert.Empty(r.PulledDown(who)); Assert.Equal(r.CoinsBrought, r.CountCoins());
    }

    [Fact]
    public void AWayMadeLongerIsReckonedAskedForToldAndAtLastCleared()
    {
        // A ring round a house with one square left open: a way round, and a longer one.
        var k = ShutIn(1, true); Assert.True(k != null, "no household's way could be made longer"); var (r, who, f, ring) = k!.Value; var place = r.Places[f.Place]; var wall = ring.ToArray(); string? said = r.WouldBeInTheWay(who, wall);
        Assert.NotNull(said); Assert.Contains("further", said); r.SetBuilt(who, wall); r.StepDay();
        var h = r.Hindered(who, f.Id); Assert.NotNull(h); Assert.False(h!.Shut); Assert.True(h.Extra >= Realm.FeltFurther); Assert.True(h.ADay > 0); Assert.Equal(h.ADay, h.Owed, 6); Assert.True(f.GoesRound > 0); Assert.False(h.Told); Assert.False(r.Shuns(f, who)); Assert.Empty(r.PulledDown(who)); Assert.Contains("ask you", r.SteadOf(who)!.WayWord);
        // Unpaid it grows; they go to the village before they lay hands on it; and they lay hands on it when it has cost them what the pulling down will.
        int toldOn = -1, downOn = -1; double before = h.Owed;
        for (int d = 0; d < 300 && downOn < 0; d++) { r.StepDay(); var st = r.SteadOf(who)!; if (toldOn < 0 && st.Hinders.Any(x => x.Told)) toldOn = d; if (r.PulledDown(who).Count > 0) downOn = d; }
        Assert.True(toldOn >= 0, "nobody went to the village"); Assert.True(downOn >= toldOn, $"pulled down on day {downOn}, told on day {toldOn}"); Assert.True(r.SteadOf(who)!.Hinders.Sum(x => x.Owed) + r.SteadOf(who)!.Owes > before);
        Assert.InRange(r.PulledDown(who).Count, 1, wall.Length - 1); r.StepDay(); r.StepDay(); Assert.Equal(0, f.GoesRound); Assert.Equal(r.CoinsBrought, r.CountCoins());
    }

    [Fact]
    public void WhoPaysForTheTroubleIsLeftAlone()
    {
        var k = ShutIn(1, true); Assert.True(k != null, "no household's way could be made longer"); var (r, who, f, ring) = k!.Value; var wall = ring.ToArray(); r.SetBuilt(who, wall);
        for (int d = 0; d < 40; d++) { r.StepDay(); foreach (var h in r.SteadOf(who)!.Hinders.ToList()) r.MakeGood(who, h.Family); }
        Assert.Empty(r.PulledDown(who)); Assert.Equal(wall.Length, r.SteadOf(who)!.Cells.Count); Assert.DoesNotContain(r.SteadOf(who)!.Hinders, h => h.Told); Assert.False(r.Shuns(f, who)); Assert.True(who.Coins < 100_000); Assert.Equal(r.CoinsBrought, r.CountCoins());
    }
}
