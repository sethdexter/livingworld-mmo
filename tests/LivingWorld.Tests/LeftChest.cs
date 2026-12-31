using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>A chest whose keeper has nothing built under it any more stands until somebody takes that ground into use; they wait, then break it up and keep what is in it.</summary>
public class LeftChest
{
    [Fact]
    public void WhoeverTakesTheGroundIntoUseFindsItInTheirWayAndWaits()
    {
        var r = new Realm(new RealmOptions { Seed = 1 }); r.RunDays(World.DaysPerYear); var who = r.Settle(0); who.Lodges = true;
        // Where will somebody plough within the year that nobody ploughs now? The same land, run on by itself, says.
        var ahead = Keeping.Read(Keeping.Write(new Kept { Land = new RealmFrames(r), You = who })).Land.Realm; for (int d = 0; d < World.DaysPerYear; d++) ahead.StepDay();
        var spots = new List<Point>(); var taken = new HashSet<int>();
        foreach (var place in r.Places.Where(p => p.Living).OrderByDescending(p => p.People))
            for (double x = -400; x <= 400 && spots.Count < 6; x += 6) for (double y = -400; y <= 400 && spots.Count < 6; y += 6)
            {
                var p = new Point(Math.Floor((place.Centre.X + x) / 2) * 2 + 1, Math.Floor((place.Centre.Y + y) / 2) * 2 + 1); int f = ahead.UsesGround(p);
                if (f >= 0 && !taken.Contains(f) && r.UsesGround(p) < 0 && r.WhyNotBuild(who, p) == null && r.WouldBeInTheWay(who, new[] { p }) == null && spots.All(q => Map.Distance(p, q) > 30)) { spots.Add(p); taken.Add(f); }
            }
        Assert.True(spots.Count >= 3, $"only {spots.Count} spots that somebody takes into use within the year");
        // A floor and a chest on each, with planks and cloth in it; then the floor is taken away again, and the land forgets that anything was built.
        var chests = new List<Chest>();
        foreach (var p in spots)
        {
            r.SetBuilt(who, new[] { p }); if (who.Has(Ware.Hammer) < 1) who.Take(Ware.Hammer, 1); who.Take(Ware.Plank, Realm.PlanksForAChest + 5); who.Take(Ware.Cloth, 2);
            var c = r.MakeChest(who, p); if (c == null) { r.StepDay(); c = r.MakeChest(who, p); } Assert.True(c != null, r.WhyNoChest(who, p)); Assert.Equal(5, r.PutIn(who, p, Ware.Plank, 5)); Assert.Equal(2, r.PutIn(who, p, Ware.Cloth, 2)); chests.Add(c!);
            Assert.Null(r.DaysToClear(c!)); r.SetBuilt(who, Array.Empty<Point>());
        }
        r.StepDay(); Assert.Null(r.SteadOf(who)); Assert.All(chests, c => { if (c.InWayOf >= 0) Assert.Equal(c.InWayOf, r.UsesGround(c.At)); Assert.Contains(c, r.Chests); Assert.Equal(0, r.Hard(c)); });
        // While nobody uses the ground they stand. Then somebody ploughs or builds there and finds one in their way: forty days they leave it be.
        Chest? found = chests.Find(c => c.InWayOf >= 0); for (int d = 0; d < World.DaysPerYear + 40 && found == null; d++) { r.StepDay(); found = chests.Find(c => c.InWayOf >= 0); }
        Assert.True(found != null, "nobody took any of the spots into use"); var family = r.Families[found!.InWayOf]; Assert.Equal(family.Id, r.UsesGround(found.At)); Assert.Equal(Realm.RentHolds - 1, r.DaysToClear(found)); Assert.Equal(r.Day - 1, found.InWaySince);
        Assert.Equal("", who.ChestLost); for (int d = 0; d < Realm.RentHolds - 2; d++) r.StepDay(); Assert.Contains(found, r.Chests); Assert.Equal(1, r.DaysToClear(found)); Assert.Equal(5, found.Has(Ware.Plank));
        // Saved and read again it is still in their way, with the same day to go.
        var back = Keeping.Read(Keeping.Write(new Kept { Land = new RealmFrames(r), You = who })).Land.Realm; var same = back.Chests.Single(c => c.At == found.At); Assert.Equal(family.Id, same.InWayOf); Assert.Equal(1, back.DaysToClear(same));
        // Then they break it up. What was in it is theirs, and its keeper hears whose it is now.
        float planks = family.Stock[(int)Ware.Plank], cloth = family.Stock[(int)Ware.Cloth]; int cleared = r.ChestsCleared; r.StepDay(); Assert.Contains(found, r.Chests); Assert.Equal(0, r.DaysToClear(found)); r.StepDay();
        Assert.DoesNotContain(found, r.Chests); Assert.Equal(cleared + 1, r.ChestsCleared); Assert.Contains(r.NameOf(family), who.ChestLost); Assert.Equal(r.Day - 1, who.ChestLostOn); Assert.Null(r.ChestOf(who, found.At));
        Assert.True(family.Stock[(int)Ware.Plank] - planks > 5 + Realm.PlanksForAChest - 1 - 3 || family.Stock[(int)Ware.Cloth] - cloth > 0.5, "nothing of it reached the household");
        Assert.Equal(r.CoinsBrought, r.CountCoins());
    }
}
