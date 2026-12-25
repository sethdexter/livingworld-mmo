using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>A house built by hand that nobody sets a plank in falls in when as much of its timber is gone as ruins any building nobody mends.</summary>
public class Ruin
{
    static IEnumerable<Point> Round(Point p) => new[] { new Point(p.X + 2, p.Y), new Point(p.X - 2, p.Y), new Point(p.X, p.Y + 2), new Point(p.X, p.Y - 2) };
    static Point[] Nine(Realm r, Settler who, Settlement place)
    {
        for (int i = 0; i < 900; i++)
        {
            var p = new Point(place.Centre.X + (10 + i * 0.2) * Math.Cos(i * 2.4), place.Centre.Y + (10 + i * 0.2) * Math.Sin(i * 2.4));
            var all = Enumerable.Range(0, 9).Select(k => new Point(Math.Round(p.X / 2) * 2 + 1 + 2 * (k % 3), Math.Round(p.Y / 2) * 2 + 1 + 2 * (k / 3))).ToArray();
            if (all.All(c => r.WhyNotBuild(who, c) == null) && r.WouldBeInTheWay(who, all) == null) return all;
        }
        throw new Xunit.Sdk.XunitException("no room for nine squares");
    }

    [Fact]
    public void AHouseNobodySeesToFallsInAndOneThatIsSeenToStands()
    {
        var r = new Realm(new RealmOptions { Seed = 1 }); r.RunDays(2); var place = r.Places.Where(p => p.Living).OrderByDescending(p => p.People).First();
        var gone = r.Settle(5000); var left = Nine(r, gone, place); var wallsLeft = left.SelectMany(p => Round(p).Where(q => !left.Contains(q)).Select(q => (p, q))).ToArray(); r.SetBuilt(gone, left, wallsLeft, null, left, 200);
        var stays = r.Settle(5000); var kept = Nine(r, stays, place); var wallsKept = kept.SelectMany(p => Round(p).Where(q => !kept.Contains(q)).Select(q => (p, q))).ToArray(); r.SetBuilt(stays, kept, wallsKept, null, kept, 200);
        // New, each has seven and a half years before it: three tenths of the timber at a twenty-fifth a year.
        Assert.Equal(7.5 * World.DaysPerYear, r.DaysToFallIn(gone)!.Value, 6); Assert.Null(r.DaysToFallIn(r.Settle(0))); int years = 0; gone.Lodges = true; stays.Lodges = true;       // both are away, as the server has it for whoever is not playing; one comes by once a year
        void Year() { for (int d = 0; d < World.DaysPerYear; d++) r.StepDay(); years++; if (stays.Has(Ware.Tool) < 1) stays.Take(Ware.Tool, 1); stays.Take(Ware.Plank, 12 - stays.Has(Ware.Plank)); while (r.PatchUp(stays, kept[4]) > 0) { } }
        // Seven years: one is seen to each year and stays tight; the other only weathers, and its roof is nearly none.
        for (int y = 0; y < 7; y++) Year(); var st = r.SteadOf(gone)!; Assert.Equal(56, st.Worn, 6); Assert.Equal(9, st.Cells.Count); Assert.False(r.FellIn(gone)); Assert.Equal(60, r.DaysToFallIn(gone)!.Value, 4); Assert.True(r.Leaks(gone) > 0.75);
        Assert.True(r.SteadOf(stays)!.Worn < 3, $"{r.SteadOf(stays)!.Worn:0.##} planks still spoiled in the house that is seen to"); Assert.Equal(0, r.Leaks(stays)); Assert.True(r.DaysToFallIn(stays) > 7 * World.DaysPerYear);
        // Half a year more and it comes down, every square, and the land hears of it. The other stands.
        for (int d = 0; d < 55; d++) r.StepDay(); Assert.False(r.FellIn(gone)); for (int d = 0; d < 8; d++) r.StepDay(); Assert.True(r.FellIn(gone)); Assert.Empty(st.Cells); Assert.Equal(9, r.PulledDown(gone).Count); Assert.Equal(0, st.Timber); Assert.Null(r.DaysToFallIn(gone));
        Assert.Contains(r.Events, e => e.Text.Contains("has fallen in")); Assert.Equal(0, r.Walled(gone, left[4])); Assert.Contains("Stand on what you have built", r.WhyNotPatch(gone, left[4])); Assert.NotNull(r.WhyNotBuild(gone, left[4]));
        Assert.Equal(9, r.SteadOf(stays)!.Cells.Count); Assert.False(r.FellIn(stays)); Assert.Empty(r.PulledDown(stays));
        // Saved and read again it is still down, and still to be cleared away.
        var back = Keeping.Read(Keeping.Write(new Kept { Land = new RealmFrames(r), You = gone })); Assert.True(back.Land.Realm.FellIn(back.You)); Assert.Equal(9, back.Land.Realm.PulledDown(back.You).Count);
        // Whoever shows the building takes the pieces off and leaves their planks and blocks lying, as for anything pulled down. Of a hundred planks the three tenths that were rotten are good for nothing; the blocks are whole.
        var lying = r.LeaveLying(gone, left[0], 100, 10); Assert.NotNull(lying); r.ClearedAway(gone); Assert.False(r.FellIn(gone)); Assert.Empty(r.PulledDown(gone)); Assert.InRange(lying!.Has(Ware.Plank), 69, 70); Assert.Null(r.WhyNotBuild(gone, left[4]));
        // Told that nothing stands there any more, the land forgets the place.
        r.SetBuilt(gone, Array.Empty<Point>(), Array.Empty<(Point, Point)>(), null, Array.Empty<Point>(), 0); r.StepDay(); Assert.Null(r.SteadOf(gone));
    }
}
