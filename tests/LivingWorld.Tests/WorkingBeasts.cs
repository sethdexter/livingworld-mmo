using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>Ploughs and carts are drawn by beasts that somebody has, and what sort of beasts people keep follows what is paid for them.</summary>
public class WorkingBeasts
{
    static Realm Grown(int days, int seed) { var r = new Realm(new RealmOptions { Seed = seed, Trolls = false }); r.RunDays(days); return r; }

    [Theory, InlineData(3), InlineData(5)]
    public void WithoutOxenLessIsSown(int seed)
    {
        // The same spring twice, and in one of them every ox is gone and no beast is left to break in. Counted on the strips of those who had oxen that spring, few or many as they are in that land.
        (double Sown, int Teams) Sown(bool none)
        {
            var r = Grown(3 * World.DaysPerYear, seed); var had = r.Families.Where(f => !f.Gone && f.Oxen > 0).Select(f => f.Id).ToHashSet();
            for (int d = 0; d < 12; d++) { if (none) foreach (var f in r.Families) { f.Oxen = 0; f.Herd = 0; f.Stock[(int)Ware.Beast] = 0; } r.StepDay(); }
            return (r.Fields.Where(x => had.Contains(x.Family)).Sum(x => x.Sown * x.Size), had.Count);
        }
        var (with, teams) = Sown(false); var (without, _) = Sown(true); Assert.True(teams > 0, "nobody has oxen"); Assert.True(without < with * 0.9, $"{with:0.0} sown with oxen by the {teams} households that had them, {without:0.0} without");
    }

    [Fact]
    public void PeopleBreakInBeastsOfTheirOwnWhenTheyHaveNone()
    {
        var r = Grown(4 * World.DaysPerYear, 5); foreach (var f in r.Families) f.Oxen = 0;
        r.RunDays(60); var farms = r.Families.Where(f => !f.Gone && r.Fields.Any(x => x.Family == f.Id)).ToList(); Assert.True(farms.Count(f => f.Oxen > 0) > farms.Count / 4); Assert.All(r.Families, f => Assert.InRange(f.Oxen, 0, 4));
        // Nobody keeps more than work pays for: there are fewer of them than of the herd they come from.
        Assert.True(r.Families.Sum(f => f.Oxen) < r.Families.Sum(f => f.Herd));
    }

    [Fact]
    public void NoCartGoesWithoutAnOxAndOxenAreSeenAtThePloughAndByTheHouse()
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 3, Trolls = false })); var r = frames.Realm; int carts = 0, ploughs = 0, homes = 0; frames.Skip(24 * 2 * World.DaysPerYear);
        for (int day = 0; day < 40; day++)
        {
            frames.Skip(11); var f = frames.Next(); frames.Skip(12);
            for (int i = 0; i < f.Count; i++) if (f.Walkers[i].Look == Look.Carter) carts++;
            foreach (var h in f.Herds.Where(h => h.Kind == Beast.Ox)) { Assert.InRange(h.Beasts, 1, 4); Assert.True(h.Family >= 0); if (h.Herder >= 0) ploughs++; else homes++; }
        }
        Assert.True(carts > 0 && ploughs > 10 && homes > 10, $"{carts} carts, {ploughs} ploughs, {homes} by a house");
        foreach (var f in r.Families) { f.Oxen = f.Horses = 0; f.Foals.Clear(); f.Herd = 0; } for (int day = 0; day < 3; day++) { frames.Skip(24); foreach (var f in r.Families) { f.Oxen = f.Horses = 0; f.Foals.Clear(); f.Herd = 0; } }
        frames.Skip(12); var last = frames.Next(); Assert.DoesNotContain(last.Walkers.Take(last.Count), w => w.Look == Look.Carter && !r.Families[r.Souls[w.Id].Family].Draws);      // unless they bought one that very day
    }

    [Fact]
    public void AVillageTurnsToSheepWhereWoolPaysAndToCowsWhereItDoesNot()
    {
        double Sheep(double wool) { var r = Grown(60, 5); for (int d = 0; d < World.DaysPerYear; d++) { foreach (var m in r.Markets) { m.Price[(int)Ware.Wool] = wool; m.Price[(int)Ware.Cheese] = 150; } r.StepDay(); } return r.Places.Where(s => s.Living && s.Flock > 1).Average(s => s.Sheep); }
        double dear = Sheep(400), cheap = Sheep(1); Assert.True(dear > 0.7 && cheap < 0.55 && dear > cheap + 0.2, $"{dear:0.00} where wool is dear, {cheap:0.00} where it is not");
    }

    [Fact]
    public void ClothesGetMadeAndWoolIsWorthSomething()
    {
        int worth = 0; foreach (int seed in new[] { 1, 3, 5 }) { var r = Grown(11 * World.DaysPerYear, seed); Assert.Contains(r.Souls, p => p.Alive && p.Calling == Job.Tailor); Assert.Contains(r.Souls, p => p.Alive && p.Calling == Job.Weaver); if (r.Markets.Max(m => m.Price[(int)Ware.Wool]) > 20) worth++; }
        Assert.True(worth >= 2);
    }
}
